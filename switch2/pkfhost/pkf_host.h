// The C API the C# side calls: console users and saves (reads, and writes of writable titles), versions, memory, timing, crash log.
#pragma once
#include <switch.h>

typedef struct { u64 hi, lo; } PkfUid;                         // AccountUid.uid[0], .uid[1]
typedef struct { u64 title_id; PkfUid uid; s64 size; } PkfSaveInfo;

// Each function returns >= 0 on success, else -(s64)Result from a service or one of these.
#define PKF_NOT_ALLOWED (-0x100000000LL)  // title not in the allow-list, or the list was already set
#define PKF_IO_FAILED   (-0x100000001LL)  // mount, open, read or directory walk failed
#define PKF_TOO_SMALL   (-0x100000002LL)  // the output buffer cannot hold the result

s64  pkf_set_allowed_titles(const u64* ids, s32 count);          // once
s64  pkf_list_users(PkfUid* out, s32 max);                        // count
s64  pkf_list_account_saves(PkfSaveInfo* out, s32 max);          // FsSaveDataType_Account, every title (metadata only)
s64  pkf_save_list_files(u64 title_id, PkfUid uid, char* buf, s32 len);  // "path\tsize\n" lines, NUL-terminated; bytes
s64  pkf_save_read_file(u64 title_id, PkfUid uid, const char* path, void* buf, s64 len);  // bytes read
s64  pkf_set_writable_titles(const u64* ids, s32 count);         // once; a subset of the allow-list (phase 2: Legends: Z-A)
s64  pkf_save_open_write(u64 title_id, PkfUid uid, s64* journal_bytes);  // one at a time; PKF_NOT_ALLOWED if not writable
s64  pkf_save_write_read(const char* path, void* buf, s64 len);  // bytes read from the save open for writing
s64  pkf_save_write_file(const char* path, const void* buf, s64 len);  // in place, same size; bytes written
s64  pkf_save_commit(void);                                       // 0; nothing is kept that was not committed
void pkf_save_close_write(void);
// Background music (pkf_music.c): one track at a time, opened paused; MP3, FLAC, WAV, Ogg Vorbis.
#define PKF_MUSIC_NONE    0
#define PKF_MUSIC_PLAYING 1
#define PKF_MUSIC_PAUSED  2
#define PKF_MUSIC_ENDED   3   // the track played to its end
s64  pkf_music_open(const char* path, s64 start_ms);   // stops the current track; 0, or PKF_IO_FAILED / -(s64)Result
void pkf_music_play(s32 playing);
void pkf_music_stop(void);
void pkf_music_gain(s32 per_mille);                    // 0..1000, heard at once
s64  pkf_music_position_ms(void);
s32  pkf_music_state(void);                            // PKF_MUSIC_*
void pkf_music_shutdown(void);                         // before the app exits: the audio thread ends
// HTTPS's lower half (pkf_tls.c): one connection at a time to port 443, certificate checked. Errors are mbedTLS's
// negative codes, or PKF_NOT_ALLOWED. roots_pem ends in a NUL that roots_len counts.
s64  pkf_tls_open(const char* host, const u8* roots_pem, s64 roots_len, s32 timeout_ms);  // 0
s64  pkf_tls_write(const u8* buf, s64 len);            // bytes written
s64  pkf_tls_read(u8* buf, s64 len);                   // bytes read; 0 at the end
void pkf_tls_close(void);
void pkf_tls_cancel(void);                             // before the app exits: waits end, nothing opens again
s64  pkf_keyboard_show(const char* text, const char* guide, s32 max_len, s32 numeric, s32 multiline, char* out, s32 out_len);  // 0 entered, 1 cancelled
s64  pkf_versions(char* firmware, s32 len, u32* kaihen_protocol);         // "unknown" and 0 when a service fails
void pkf_register_mono_heap(u64 size, u64 (*used)(void));
void pkf_memory(u64* heap_total, u64* malloc_used, u64* mono_used);  // malloc = libounce's mimalloc
u64  pkf_ms_since_main(void);
u64  pkf_core_mask(void);          // the CPU cores this process may run threads on (bit n = core n)
s64  pkf_pin_thread(s32 core);     // moves the calling thread to one core (libnx starts every thread on the same one)
s64  pkf_live_log(void);         // defined by the host (main.c): netload.py --log; 0, or PKF_NOT_ALLOWED / PKF_IO_FAILED
bool pkf_send_report(void);      // defined by the host (run_report.c): netload.py --report; false when the PC is not listening
// Horizon does not time-slice threads of equal priority on one core, so a busy background thread there stops the UI.
// The UI thread claims the process's first core; every other managed thread is placed on the remaining ones in turn.
// The SD card refuses names with non-ASCII bytes or : * ? " < > | \ ; its paths go through pkf_names.c's %XX form.
s64  pkf_sd_names_install(void);    // once, before the app touches the SD card; 0, or PKF_IO_FAILED
s32  pkf_claim_ui_core(void);       // pins the calling (UI) thread to the first core; returns that core, or -1
s32  pkf_place_worker_thread(void); // pins the calling thread to the next non-UI core; returns it, or -1 (UI thread)
void pkf_install_crash_log(const char* dir);                     // <dir>/crash-pending.txt: kept and filled on a CPU exception
void pkf_exit_mark(const char* step);   // appends one line to <dir>/exit-trace.txt (dir from pkf_install_crash_log)

// The console's shared font of libnx's PlSharedFontType type: its bytes stay in memory for as long as the app runs.
s64  pkf_shared_font(s32 type, const void** data, u64* size);

void pkf_keep_awake(s32 on);                          // 1: no dimming or auto-sleep while PKForge runs; 0: as usual
s64  pkf_rumble(float amplitude, float frequency);   // every controller that rumbles; amplitude 0 stops it

// The screen and input (pkf_video.c). Touch is in the frame's pixels; raw_max_* is the largest raw touch value
// seen, to calibrate the Switch 2's touch range. quit is set when + is pressed (the phase 0 spike's way out).
// The app reads the fields after raw_max_y: held buttons, both sticks (-32767..32767, up positive), the touch in
// libnx's raw 1280x720, and applet_quit, set once the system asks the app to close (appletMainLoop returned false).
#define PKF_MAX_TOUCHES 10
typedef struct {
    s32 touch_count, touch_x, touch_y;
    u64 buttons_down;
    s32 quit;
    s32 raw_max_x, raw_max_y;
    u64 buttons_held;
    s32 stick_lx, stick_ly, stick_rx, stick_ry;
    s32 raw_x, raw_y;
    s32 applet_quit;
    s32 touches;                                // every touch point now, each with HID's finger id, in raw 1280x720
    struct { s32 id, x, y; } touch[PKF_MAX_TOUCHES];
} PkfInput;
// With try_gpu: an OpenGL ES 3 context on EGL (OunceVK), current on the calling thread, drawn with pkf_gpu_swap;
// returns 1. Without it, or when an EGL step fails (why names it): a linear RGBA8888 framebuffer on the default
// window, double-buffered, drawn with pkf_present; returns 0.
s64  pkf_video_init(s32 width, s32 height, s32 try_gpu, char* why, s32 why_len);
s64  pkf_gpu_swap(void);   // shows the GPU frame; waits for the display (swap interval 1)
s64  pkf_present(const void* rgba, s32 stride);  // copies one frame in; waits for a free buffer (display pacing).
void pkf_present_times(u64* out);  // total ns waiting for a buffer, copying and queueing, then the frame count
                                                 // Draw elsewhere: the framebuffer is very slow to read on Switch 2.
s64  pkf_poll(PkfInput* out);
void pkf_video_exit(void);
