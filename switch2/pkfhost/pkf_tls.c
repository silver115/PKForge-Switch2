// HTTPS's lower half for the gift updates: one TLS connection at a time (mbedTLS), always with the server's
// certificate checked against the given roots, its name and its dates. The C# side speaks HTTP over it.
#include "pkf_host.h"

#include <errno.h>
#include <fcntl.h>
#include <netdb.h>
#include <poll.h>
#include <stdatomic.h>
#include <string.h>
#include <sys/socket.h>
#include <time.h>
#include <unistd.h>

#include <mbedtls/ctr_drbg.h>
#include <mbedtls/entropy.h>
#include <mbedtls/net_sockets.h>
#include <mbedtls/ssl.h>
#include <mbedtls/x509_crt.h>

bool socket_try_init_thread_safe();  // mono-nx/core.c

#define SLICE_MS 100  // how soon a wait notices pkf_tls_cancel

static atomic_bool s_cancelled;
static struct {
    bool open;
    int fd;
    s32 timeout_ms;
    mbedtls_ssl_context ssl;
    mbedtls_ssl_config config;
    mbedtls_x509_crt roots;
    mbedtls_entropy_context entropy;
    mbedtls_ctr_drbg_context rng;
} s;

static bool wait_for(short events) {
    for (s32 waited = 0; waited < s.timeout_ms; waited += SLICE_MS) {
        if (atomic_load(&s_cancelled)) return false;
        struct pollfd p = { .fd = s.fd, .events = events };
        int ready = poll(&p, 1, SLICE_MS);
        if (ready > 0) return true;
        if (ready < 0 && errno != EINTR) return false;
    }
    return false;
}

static bool would_block(void) { return errno == EAGAIN || errno == EWOULDBLOCK; }

static int bio_send(void* ctx, const unsigned char* buf, size_t len) {
    for (;;) {
        ssize_t n = send(s.fd, buf, len, 0);
        if (n >= 0) return (int)n;
        if (errno == EINTR) continue;
        if (!would_block() || !wait_for(POLLOUT)) return MBEDTLS_ERR_NET_SEND_FAILED;
    }
}

static int bio_recv(void* ctx, unsigned char* buf, size_t len) {
    for (;;) {
        ssize_t n = recv(s.fd, buf, len, 0);
        if (n >= 0) return (int)n;
        if (errno == EINTR) continue;
        if (!would_block() || !wait_for(POLLIN)) return MBEDTLS_ERR_NET_RECV_FAILED;
    }
}

static s64 stamp(int year, int mon, int day, int hour, int min, int sec) {
    return ((((s64)year * 100 + mon) * 100 + day) * 100 + hour) * 10000 + min * 100 + sec;
}

static s64 stamp_of(const mbedtls_x509_time* t) { return stamp(t->year, t->mon, t->day, t->hour, t->min, t->sec); }

// The portlib's mbedTLS is built without MBEDTLS_HAVE_TIME_DATE, so it accepts expired certificates by itself.
static int check_dates(void* ctx, mbedtls_x509_crt* crt, int depth, uint32_t* flags) {
    time_t now = time(NULL);
    struct tm utc;
    if (!gmtime_r(&now, &utc)) return MBEDTLS_ERR_X509_FATAL_ERROR;
    s64 today = stamp(utc.tm_year + 1900, utc.tm_mon + 1, utc.tm_mday, utc.tm_hour, utc.tm_min, utc.tm_sec);
    if (today < stamp_of(&crt->valid_from)) *flags |= MBEDTLS_X509_BADCERT_FUTURE;
    if (today > stamp_of(&crt->valid_to)) *flags |= MBEDTLS_X509_BADCERT_EXPIRED;
    return 0;
}

static bool connect_to(const char* host) {
    struct addrinfo hints = { .ai_family = AF_INET, .ai_socktype = SOCK_STREAM }, *found = NULL;
    if (getaddrinfo(host, "443", &hints, &found) != 0) return false;
    for (struct addrinfo* a = found; a; a = a->ai_next) {
        s.fd = socket(a->ai_family, a->ai_socktype, a->ai_protocol);
        if (s.fd < 0) continue;
        int error = 0;
        socklen_t len = sizeof(error);
        if (fcntl(s.fd, F_SETFL, fcntl(s.fd, F_GETFL, 0) | O_NONBLOCK) == 0
            && (connect(s.fd, a->ai_addr, a->ai_addrlen) == 0
                || (errno == EINPROGRESS && wait_for(POLLOUT) && getsockopt(s.fd, SOL_SOCKET, SO_ERROR, &error, &len) == 0 && error == 0)))
            break;
        close(s.fd);
        s.fd = -1;
    }
    freeaddrinfo(found);
    return s.fd >= 0;
}

void pkf_tls_close(void) {
    if (!s.open) return;
    if (s.fd >= 0) {
        mbedtls_ssl_close_notify(&s.ssl);
        close(s.fd);
    }
    mbedtls_ssl_free(&s.ssl);
    mbedtls_ssl_config_free(&s.config);
    mbedtls_x509_crt_free(&s.roots);
    mbedtls_ctr_drbg_free(&s.rng);
    mbedtls_entropy_free(&s.entropy);
    s.open = false;
}

s64 pkf_tls_open(const char* host, const u8* roots_pem, s64 roots_len, s32 timeout_ms) {
    if (s.open || atomic_load(&s_cancelled)) return PKF_NOT_ALLOWED;
    if (!socket_try_init_thread_safe()) return PKF_IO_FAILED;
    s.open = true;
    s.fd = -1;
    s.timeout_ms = timeout_ms;
    mbedtls_ssl_init(&s.ssl);
    mbedtls_ssl_config_init(&s.config);
    mbedtls_x509_crt_init(&s.roots);
    mbedtls_ctr_drbg_init(&s.rng);
    mbedtls_entropy_init(&s.entropy);

    int rc = mbedtls_ctr_drbg_seed(&s.rng, mbedtls_entropy_func, &s.entropy, NULL, 0);
    // A positive count is roots this mbedTLS cannot read; the others still work.
    if (rc == 0 && (rc = mbedtls_x509_crt_parse(&s.roots, roots_pem, (size_t)roots_len)) > 0) rc = 0;
    if (rc == 0) rc = mbedtls_ssl_config_defaults(&s.config, MBEDTLS_SSL_IS_CLIENT, MBEDTLS_SSL_TRANSPORT_STREAM, MBEDTLS_SSL_PRESET_DEFAULT);
    if (rc == 0) {
        mbedtls_ssl_conf_min_version(&s.config, MBEDTLS_SSL_MAJOR_VERSION_3, MBEDTLS_SSL_MINOR_VERSION_3);  // TLS 1.2
        mbedtls_ssl_conf_authmode(&s.config, MBEDTLS_SSL_VERIFY_REQUIRED);
        mbedtls_ssl_conf_ca_chain(&s.config, &s.roots, NULL);
        mbedtls_ssl_conf_verify(&s.config, check_dates, NULL);
        mbedtls_ssl_conf_rng(&s.config, mbedtls_ctr_drbg_random, &s.rng);
        rc = mbedtls_ssl_setup(&s.ssl, &s.config);
    }
    if (rc == 0) rc = mbedtls_ssl_set_hostname(&s.ssl, host);  // sent as SNI, and checked against the certificate
    if (rc == 0 && !connect_to(host)) rc = MBEDTLS_ERR_NET_CONNECT_FAILED;
    if (rc == 0) {
        mbedtls_ssl_set_bio(&s.ssl, NULL, bio_send, bio_recv, NULL);
        rc = mbedtls_ssl_handshake(&s.ssl);
    }
    if (rc != 0) pkf_tls_close();
    return rc;
}

s64 pkf_tls_write(const u8* buf, s64 len) {
    return s.open ? mbedtls_ssl_write(&s.ssl, buf, (size_t)len) : PKF_NOT_ALLOWED;
}

s64 pkf_tls_read(u8* buf, s64 len) {
    if (!s.open) return PKF_NOT_ALLOWED;
    int n = mbedtls_ssl_read(&s.ssl, buf, (size_t)len);
    return n == MBEDTLS_ERR_SSL_PEER_CLOSE_NOTIFY || n == MBEDTLS_ERR_SSL_CONN_EOF ? 0 : n;
}

void pkf_tls_cancel(void) { atomic_store(&s_cancelled, true); }
