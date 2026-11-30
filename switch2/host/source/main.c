// PKForge for Switch 2, phase 0 host: runs the spike (switch2/spike) on Mono, with the IL in romfs.
// Built from mono-nx's native/interpreter/source/main.c and native/aot/source/main.c (MIT, see mono-nx/LICENSE).
//   make               Mono interpreter                        PKF_AOT_MODE=interpreter
//   make JIT=1         Mono's JIT, on kaiHEN's JIT memory       PKF_AOT_MODE=jit
//   make AOT=1         full AOT (build.sh aot makes the objects) PKF_AOT_MODE=full
//   make AOT=1 JIT=1   AOT code, with the JIT for what it lacks PKF_AOT_MODE=aot+jit
#include <dirent.h>
#include <pthread.h>
#include <stdatomic.h>
#include <stdint.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#include <arpa/inet.h>
#include <sys/stat.h>
#include <unistd.h>
#include "core.h"
#include "dl_shim_base.h"
#include "pkf_host.h"
#include <mono/metadata/profiler.h>

#define PKF_LOGS "sdmc:/switch/PKForge/logs"

#if PKF_AOT
#define STATIC_MONO_SYM(x) do { extern void* x; mono_aot_register_module(x); } while (0)
#endif

#if PKF_AOT && PKF_JIT
#define PKF_MONO_MODE MONO_AOT_MODE_NORMAL
#define PKF_AOT_MODE_NAME "aot+jit"
#elif PKF_AOT
#define PKF_MONO_MODE MONO_AOT_MODE_FULL
#define PKF_AOT_MODE_NAME "full"
#elif PKF_JIT
#define PKF_MONO_MODE MONO_AOT_MODE_NORMAL
#define PKF_AOT_MODE_NAME "jit"
#else
#define PKF_MONO_MODE MONO_AOT_MODE_INTERP_ONLY
#define PKF_AOT_MODE_NAME "interpreter"
#endif

#if !DLSHIM_DISABLE
// Code that is interpreted or JIT-compiled finds the spike's [DllImport("pkfhost")] functions here; full AOT
// links them directly. mono-nx's dl_shim answers NULL for this name, so Mono asks this fallback next.
static void* pkfhost_load(const char* name, int flags, char** err, void* user_data) {
    return name && strcmp(name, "pkfhost") == 0 ? (void*)(intptr_t)0xABC00200 : NULL;
}

static void* pkfhost_symbol(void* handle, const char* name, char** err, void* user_data) {
    SYM_RESOLVE_EXISTING(pkf_set_allowed_titles);
    SYM_RESOLVE_EXISTING(pkf_list_users);
    SYM_RESOLVE_EXISTING(pkf_list_account_saves);
    SYM_RESOLVE_EXISTING(pkf_save_list_files);
    SYM_RESOLVE_EXISTING(pkf_save_read_file);
    SYM_RESOLVE_EXISTING(pkf_set_writable_titles);
    SYM_RESOLVE_EXISTING(pkf_save_open_write);
    SYM_RESOLVE_EXISTING(pkf_save_write_read);
    SYM_RESOLVE_EXISTING(pkf_save_write_file);
    SYM_RESOLVE_EXISTING(pkf_save_commit);
    SYM_RESOLVE_EXISTING(pkf_save_close_write);
    SYM_RESOLVE_EXISTING(pkf_keyboard_show);
    SYM_RESOLVE_EXISTING(pkf_music_open);
    SYM_RESOLVE_EXISTING(pkf_music_play);
    SYM_RESOLVE_EXISTING(pkf_music_stop);
    SYM_RESOLVE_EXISTING(pkf_music_gain);
    SYM_RESOLVE_EXISTING(pkf_music_position_ms);
    SYM_RESOLVE_EXISTING(pkf_music_state);
    SYM_RESOLVE_EXISTING(pkf_music_shutdown);
    SYM_RESOLVE_EXISTING(pkf_tls_open);
    SYM_RESOLVE_EXISTING(pkf_tls_write);
    SYM_RESOLVE_EXISTING(pkf_tls_read);
    SYM_RESOLVE_EXISTING(pkf_tls_close);
    SYM_RESOLVE_EXISTING(pkf_tls_cancel);
    SYM_RESOLVE_EXISTING(pkf_versions);
    SYM_RESOLVE_EXISTING(pkf_memory);
    SYM_RESOLVE_EXISTING(pkf_ms_since_main);
    SYM_RESOLVE_EXISTING(pkf_core_mask);
    SYM_RESOLVE_EXISTING(pkf_pin_thread);
    SYM_RESOLVE_EXISTING(pkf_video_init);
    SYM_RESOLVE_EXISTING(pkf_present);
    SYM_RESOLVE_EXISTING(pkf_poll);
    SYM_RESOLVE_EXISTING(pkf_video_exit);
    SYM_RESOLVE_EXISTING(pkf_live_log);
    return NULL;
}

static void* pkfhost_close(void* handle, void* user_data) { return NULL; }
#endif

// .NET's Brotli decoder (libbrotlidec.a, linked for System.IO.Compression.Native); its header does not ship.
int BrotliDecoderDecompress(size_t encoded_size, const uint8_t* encoded, size_t* decoded_size, uint8_t* decoded);
#define PKF_BROTLI_SUCCESS 1

// build.sh ships most assemblies as /<name>.dll.br (switch2/host/romfs-tool.cs): an 8-byte little-endian length, then
// Brotli. Unpacked into memory that Mono keeps for good, as it keeps a file it read. false: missing or damaged.
static bool pkf_unpack_file(const char* packed_path, uint8_t** out, uint64_t* out_length) {
    FILE* file = fopen(packed_path, "rb");
    if (!file)
        return false;
    fseek(file, 0, SEEK_END);
    long size = ftell(file);
    fseek(file, 0, SEEK_SET);
    uint8_t* packed = size > 8 ? malloc((size_t)size) : NULL;
    bool read = packed && fread(packed, 1, (size_t)size, file) == (size_t)size;
    fclose(file);
    uint64_t length = 0;
    if (read)
        memcpy(&length, packed, sizeof length);  // little-endian, as the console is
    uint8_t* data = read && length > 0 && length <= UINT32_MAX ? malloc((size_t)length) : NULL;
    size_t unpacked = (size_t)length;
    bool ok = data && BrotliDecoderDecompress((size_t)size - 8, packed + 8, &unpacked, data) == PKF_BROTLI_SUCCESS
        && unpacked == length;
    free(packed);
    if (!ok) {
        free(data);
        return false;
    }
    *out = data;
    *out_length = length;
    return true;
}

// Unpacking every assembly one after another on the UI core added 0.46 s to the start (2026-11-29), so the worker
// cores unpack them all, largest first, while Mono starts; the preload hook waits only for one not yet done.
typedef struct {
    char packed_path[300];
    long packed_size;
    uint8_t* data;
    uint64_t length;
    int state;  // 0 waiting, 1 unpacked, 2 failed
} PkfUnpack;

static PkfUnpack* s_unpacks;
static int s_unpack_count;
static atomic_int s_unpack_next;
static pthread_mutex_t s_unpack_lock = PTHREAD_MUTEX_INITIALIZER;
static pthread_cond_t s_unpack_done = PTHREAD_COND_INITIALIZER;

static void* pkf_unpack_worker(void* unused) {
    (void)unused;
    pkf_place_worker_thread();
    for (int i; (i = atomic_fetch_add(&s_unpack_next, 1)) < s_unpack_count;) {
        PkfUnpack* job = &s_unpacks[i];
        uint8_t* data = NULL;
        uint64_t length = 0;
        bool ok = pkf_unpack_file(job->packed_path, &data, &length);
        pthread_mutex_lock(&s_unpack_lock);
        job->data = data;
        job->length = length;
        job->state = ok ? 1 : 2;
        pthread_cond_broadcast(&s_unpack_done);
        pthread_mutex_unlock(&s_unpack_lock);
    }
    return NULL;
}

static int pkf_by_size_descending(const void* a, const void* b) {
    long x = ((const PkfUnpack*)a)->packed_size, y = ((const PkfUnpack*)b)->packed_size;
    return (x < y) - (x > y);
}

static void pkf_unpack_start(void) {
    DIR* dir = opendir("/");
    if (!dir)
        return;
    int capacity = 0;
    for (struct dirent* entry; (entry = readdir(dir));) {
        size_t n = strlen(entry->d_name);
        if (n <= 7 || n >= sizeof s_unpacks[0].packed_path - 1 || strcmp(entry->d_name + n - 7, ".dll.br") != 0)
            continue;
        if (s_unpack_count == capacity) {
            PkfUnpack* grown = realloc(s_unpacks, (size_t)(capacity = capacity ? capacity * 2 : 64) * sizeof *s_unpacks);
            if (!grown)
                break;
            s_unpacks = grown;
        }
        PkfUnpack* job = &s_unpacks[s_unpack_count++];
        memset(job, 0, sizeof *job);
        snprintf(job->packed_path, sizeof job->packed_path, "/%s", entry->d_name);
        struct stat info;
        job->packed_size = stat(job->packed_path, &info) == 0 ? (long)info.st_size : 0;
    }
    closedir(dir);
    qsort(s_unpacks, (size_t)s_unpack_count, sizeof *s_unpacks, pkf_by_size_descending);
    int workers = __builtin_popcountll(pkf_core_mask()) - 1;
    for (int i = 0; i < (workers > 0 ? workers : 1); i++) {
        pthread_t thread;
        if (pthread_create(&thread, NULL, pkf_unpack_worker, NULL) == 0)
            pthread_detach(thread);
    }
    io_debugf("Unpacking %d assemblies on %d worker cores", s_unpack_count, workers);
}

static MonoAssembly* pkf_open_packed(const char* path) {
    char packed_path[310];
    snprintf(packed_path, sizeof packed_path, "%s.br", path);
    u64 start = pkf_ms_since_main();
    uint8_t* data = NULL;
    uint64_t length = 0;
    bool ok = false;
    PkfUnpack* job = NULL;
    for (int i = 0; i < s_unpack_count && !job; i++)
        if (strcmp(s_unpacks[i].packed_path, packed_path) == 0)
            job = &s_unpacks[i];
    if (job) {
        pthread_mutex_lock(&s_unpack_lock);
        while (job->state == 0)
            pthread_cond_wait(&s_unpack_done, &s_unpack_lock);
        ok = job->state == 1;
        data = job->data;
        length = job->length;
        pthread_mutex_unlock(&s_unpack_lock);
    } else {
        ok = pkf_unpack_file(packed_path, &data, &length);
    }
    if (!ok) {
        if (job || access(packed_path, F_OK) == 0)
            io_debugf("Could not unpack %s", packed_path);
        return NULL;
    }
    MonoImageOpenStatus status;
    MonoImage* image = mono_image_open_from_data_with_name((char*)data, (uint32_t)length, 0, &status, 0, path);
    if (!image) {
        free(data);
        io_debugf("Unpacked %s is not an assembly (%d)", packed_path, (int)status);
        return NULL;
    }
    MonoAssembly* assembly = mono_assembly_load_from_full(image, path, &status, 0);
    io_debugf("Unpacked %s: %u bytes, waited %llu ms", path, (unsigned)length, (unsigned long long)(pkf_ms_since_main() - start));
    return assembly;
}

// Finds an assembly as /<name>.dll in romfs. Full AOT loads every assembly a module references while CoreLib's
// own module loads, inside mono_jit_init: before Mono installs its default search (mono_runtime_init) and before
// managed code can run, so without this hook Mono falls back to managed resolution there and the process dies.
static MonoAssembly* pkf_preload(MonoAssemblyName* aname, char** assemblies_path, void* user_data) {
    const char* name = mono_assembly_name_get_name(aname);
    const char* culture = mono_assembly_name_get_culture(aname);
    if (!name)
        return NULL;
    // A reference cycle: AOT modules load their references before their own assembly is listed as loaded,
    // so an assembly that is still loading is found through its image.
    MonoImage* image = mono_image_loaded(name);
    if (image && mono_image_get_assembly(image))
        return mono_image_get_assembly(image);
    if (strcmp(name, "System.Private.CoreLib") == 0 || (culture && *culture))
        return NULL;  // CoreLib has its own path; satellite assemblies do not ship
    char path[300];
    snprintf(path, sizeof path, "/%s.dll", name);
    MonoImageOpenStatus status;
    if (access(path, F_OK) == 0)
        return mono_assembly_open(path, &status);
    return pkf_open_packed(path);
}

// Each managed thread Mono starts (the thread pool, tasks, timers) leaves the UI thread's core: libnx starts every
// thread on one core, and Horizon does not time-slice equal priorities, so a busy one there would stop the UI.
static void pkf_thread_started(MonoProfiler* profiler, uintptr_t tid) {
    (void)profiler;
    (void)tid;
    static int logged;
    s32 core = pkf_place_worker_thread();
    if (core >= 0 && logged++ < 16) io_debugf("Managed thread placed on core %d", core);
}

// netload.py --log listens for the log on the PC. The loader passes the PC's address on every netload, so this
// argument says whether to use it.
static bool g_live_log_wanted;
// netload.py --report: after quitting, send the PC this run's report before going back to the loader (run_report.c).
static bool g_send_report;

// The log also goes live to the PC that netloaded the .nro. The app calls this once Mono runs: with sockets started
// on the main thread before Mono, the app died on Home ("mono_coop_cond_broadcast Cannot transition thread ...").
s64 pkf_live_log(void) {
    if (!g_live_log_wanted || !__nxlink_host.s_addr)
        return PKF_NOT_ALLOWED;
    socket_esnure_init_thread_safe();
    int sock = nxlinkConnectToHost(false, false);
    if (sock < 0)
        return PKF_IO_FAILED;
    io_stdio_tee_socket(sock);
    io_debugf("Live log to the PC: connected");
    return 0;
}

int main(int argc, char* argv[])
{
    // First: the SD card refuses some of the names PKForge writes (event cards in Japanese, "Legends: Z-A").
    pkf_sd_names_install();
    mkdir("sdmc:/switch/PKForge", 0777);
    mkdir(PKF_LOGS, 0777);
    pkf_install_crash_log(PKF_LOGS);
    setenv("DOTNET_SYSTEM_GLOBALIZATION_INVARIANT", "1", 1);
    setenv("PKF_AOT_MODE", PKF_AOT_MODE_NAME, 1);

    if (R_FAILED(romfsInit())) {
        fatal_error("The .nro has no romfs (the spike's assemblies live there)");
        return 1;
    }
    // Mono does not take "romfs:" paths, so from here the assemblies are "/<name>.dll" (aot_config.ini).
    chdir("romfs:/");
    if (!application_initialize("romfs:/aot_config.ini"))
        return 1;
    for (int i = 1; i < argc; i++)
    {
        if (strcmp(argv[i], "--live-log") == 0)
            g_live_log_wanted = true;
        if (strcmp(argv[i], "--report") == 0)
            g_send_report = true;
    }
    // Every run, netloaded too, ends the whole application when it quits (aot_config.ini's exit_process_on_end). A run
    // that went back to the loader left Mono's threads behind, and the next .nro started in that process crashed as it
    // started (2026-11-26 and 11-27, each time at the old run's heap address), so each run starts from HOME instead.
    // Which loader started this run (logged for test runs).
    if (envGetLoaderInfoSize())
        io_debugf("Loader: %.*s", (int)envGetLoaderInfoSize(), envGetLoaderInfo());
    io_debugf("Mode: %s", PKF_AOT_MODE_NAME);

#if PKF_AOT
    io_debugf("Registering the AOT modules");
    #include "mono_symbols.h"
    io_debugf("AOT modules registered");
#endif
    mono_jit_set_aot_mode(PKF_MONO_MODE);
#if PKF_TRACE
    // Every Mono log channel at debug level, through mono-nx's handler into our log (make TRACE=1).
    g_config.mono_runtime_logging = g_config.mononx_logging = true;
#endif
    application_configure_mono();
#if !DLSHIM_DISABLE
    mono_dl_fallback_register(pkfhost_load, pkfhost_symbol, pkfhost_close, NULL);
#endif
    mono_install_assembly_preload_hook(pkf_preload, NULL);
    io_debugf("UI thread on core %d", pkf_claim_ui_core());
    pkf_unpack_start();
    mono_profiler_set_thread_started_callback(mono_profiler_create(NULL), pkf_thread_started);

    io_debugf("Starting Mono");
    MonoDomain* domain = mono_jit_init("PKForge");
    if (!domain) {
        fatal_error("Failed to initialize the Mono domain");
        return 1;
    }
    io_debugf("Loading assembly %s", g_config.default_assembly);
    MonoAssembly* assembly = mono_domain_assembly_open(domain, g_config.default_assembly);
    if (!assembly) {
        fatal_error("Failed to load the spike assembly");
        return 1;
    }

    // Main gets the .nro's path (the spike's size check), then the loader's arguments (netload.py --script).
    char* monoargs[64] = { g_config.default_assembly, argc > 0 ? argv[0] : "" };
    int monoargc = 2;
    for (int i = 1; i < argc && monoargc < 64; i++)
        monoargs[monoargc++] = argv[i];
    int code = mono_jit_exec(domain, assembly, monoargc, monoargs);
    io_debugf("Main returned %d", code);

    pkf_exit_mark("main: Mono returned");
    mono_jit_cleanup(domain);
    pkf_exit_mark("main: Mono cleaned up");
    romfsExit();
    if (g_send_report && __nxlink_host.s_addr)
        pkf_send_report();
    pkf_exit_mark("main: report sent or skipped");
    application_terminate();
    pkf_exit_mark("main: terminated, running the exit handlers");
    return code;
}
