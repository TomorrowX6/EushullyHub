#include "sync_internal.h"

#ifdef ALICEHUB_SYNC_HAS_FTP

#include <ctype.h>
#include <errno.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#include <time.h>

#ifdef ALICEHUB_SYNC_TLS_OPENSSL
#include <openssl/err.h>
#include <openssl/ssl.h>
#include <openssl/x509v3.h>
#elif defined(ALICEHUB_SYNC_TLS_MBEDTLS)
#include <mbedtls/ctr_drbg.h>
#include <mbedtls/entropy.h>
#include <mbedtls/error.h>
#include <mbedtls/net_sockets.h>
#include <mbedtls/ssl.h>
#include <mbedtls/x509_crt.h>
#ifdef __APPLE__
#include <CoreFoundation/CoreFoundation.h>
#include <Security/Security.h>
#elif defined(_WIN32)
#include <wincrypt.h>
#endif
#endif

typedef enum {
    FTP_TLS_NONE = 0,
    FTP_TLS_EXPLICIT = 1,
    FTP_TLS_IMPLICIT = 2,
} FtpTlsMode;

typedef struct {
    alice_socket_t fd;
    bool use_tls;
#ifdef ALICEHUB_SYNC_TLS_OPENSSL
    SSL *ssl;
#elif defined(ALICEHUB_SYNC_TLS_MBEDTLS)
    mbedtls_ssl_context ssl;
    bool ssl_inited;
#endif
} FtpStream;

typedef struct {
    FtpTlsMode tls_mode;
    bool tls_insecure;
    bool has_mlsd;
    bool has_mlst;
    char host[ALICE_SYNC_HOST_SIZE];
    char peer_ip[64];
    char base_dir[ALICE_SYNC_PATH_SIZE];
    FtpStream ctrl;
    char rbuf[4096];
    size_t rpos;
    size_t rlen;
#ifdef ALICEHUB_SYNC_TLS_OPENSSL
    SSL_CTX *ssl_ctx;
#elif defined(ALICEHUB_SYNC_TLS_MBEDTLS)
    mbedtls_ssl_config ssl_conf;
    mbedtls_entropy_context entropy;
    mbedtls_ctr_drbg_context drbg;
    mbedtls_x509_crt cacert;
    mbedtls_ssl_session saved_session;
    bool has_saved_session;
    bool tls_inited;
#endif
} FtpImpl;

/* ---------------- Pluggable TLS Stream Layer (OpenSSL / mbedTLS) ---------------- */

#if defined(ALICEHUB_SYNC_TLS_MBEDTLS) && defined(_WIN32)
static void ftp_load_windows_root_cas(mbedtls_x509_crt *cacert)
{
    HCERTSTORE store = CertOpenSystemStoreA(0, "ROOT");
    if (!store)
        return;
    PCCERT_CONTEXT cert = NULL;
    while ((cert = CertEnumCertificatesInStore(store, cert)) != NULL) {
        if (cert->dwCertEncodingType == X509_ASN_ENCODING &&
            cert->pbCertEncoded && cert->cbCertEncoded > 0) {
            (void)mbedtls_x509_crt_parse_der(cacert, cert->pbCertEncoded, cert->cbCertEncoded);
        }
    }
    CertCloseStore(store, 0);
}
#endif

static bool ftp_tls_ctx_init(FtpImpl *impl, char *err, size_t err_cap)
{
    if (impl->tls_mode == FTP_TLS_NONE)
        return true;
#ifdef ALICEHUB_SYNC_TLS_OPENSSL
    impl->ssl_ctx = SSL_CTX_new(TLS_client_method());
    if (!impl->ssl_ctx) {
        alice_sync_set_err(err, err_cap, "Failed to initialize OpenSSL context");
        return false;
    }
    SSL_CTX_set_min_proto_version(impl->ssl_ctx, TLS1_2_VERSION);
    if (!impl->tls_insecure) {
        SSL_CTX_set_default_verify_paths(impl->ssl_ctx);
        SSL_CTX_set_verify(impl->ssl_ctx, SSL_VERIFY_PEER, NULL);
    } else {
        SSL_CTX_set_verify(impl->ssl_ctx, SSL_VERIFY_NONE, NULL);
    }
    return true;
#elif defined(ALICEHUB_SYNC_TLS_MBEDTLS)
    mbedtls_ssl_config_init(&impl->ssl_conf);
    mbedtls_entropy_init(&impl->entropy);
    mbedtls_ctr_drbg_init(&impl->drbg);
    mbedtls_x509_crt_init(&impl->cacert);
    mbedtls_ssl_session_init(&impl->saved_session);
    impl->tls_inited = true;

    const char *pers = "alicehub_ftps";
    int rc = mbedtls_ctr_drbg_seed(&impl->drbg, mbedtls_entropy_func, &impl->entropy,
                                   (const unsigned char *)pers, strlen(pers));
    if (rc != 0) {
        alice_sync_set_err(err, err_cap, "FTPS RNG init failed (%d)", rc);
        return false;
    }
    rc = mbedtls_ssl_config_defaults(&impl->ssl_conf, MBEDTLS_SSL_IS_CLIENT,
                                     MBEDTLS_SSL_TRANSPORT_STREAM, MBEDTLS_SSL_PRESET_DEFAULT);
    if (rc != 0) {
        alice_sync_set_err(err, err_cap, "FTPS TLS config failed (%d)", rc);
        return false;
    }
    mbedtls_ssl_conf_rng(&impl->ssl_conf, mbedtls_ctr_drbg_random, &impl->drbg);
    if (impl->tls_insecure) {
        mbedtls_ssl_conf_authmode(&impl->ssl_conf, MBEDTLS_SSL_VERIFY_NONE);
    } else {
#ifdef __APPLE__
        /* Apple platforms validate the full peer chain and hostname via Security.framework
           (SecTrustEvaluateWithError) right after handshake, honoring system & user CAs. */
        mbedtls_ssl_conf_authmode(&impl->ssl_conf, MBEDTLS_SSL_VERIFY_OPTIONAL);
#else
#ifdef ALICEHUB_SYNC_CA_BUNDLE_PATH
        (void)mbedtls_x509_crt_parse_file(&impl->cacert, ALICEHUB_SYNC_CA_BUNDLE_PATH);
#endif
#ifdef __ANDROID__
        (void)mbedtls_x509_crt_parse_path(&impl->cacert, "/apex/com.android.conscrypt/cacerts");
        (void)mbedtls_x509_crt_parse_path(&impl->cacert, "/system/etc/security/cacerts");
#endif
#ifdef __OHOS__
        (void)mbedtls_x509_crt_parse_file(&impl->cacert, "/etc/ssl/certs/cacert.pem");
        (void)mbedtls_x509_crt_parse_path(&impl->cacert, "/etc/security/certificates");
#endif
#ifdef _WIN32
        ftp_load_windows_root_cas(&impl->cacert);
#endif
        (void)mbedtls_x509_crt_parse_file(&impl->cacert, "/etc/ssl/certs/ca-certificates.crt");
        (void)mbedtls_x509_crt_parse_file(&impl->cacert, "/etc/ssl/cert.pem");
        mbedtls_ssl_conf_ca_chain(&impl->ssl_conf, &impl->cacert, NULL);
        mbedtls_ssl_conf_authmode(&impl->ssl_conf, MBEDTLS_SSL_VERIFY_REQUIRED);
#endif
    }
    return true;
#else
    alice_sync_set_err(err, err_cap, "FTPS is not enabled in this build (no TLS backend)");
    return false;
#endif
}

static void ftp_tls_ctx_free(FtpImpl *impl)
{
#ifdef ALICEHUB_SYNC_TLS_OPENSSL
    if (impl->ssl_ctx) {
        SSL_CTX_free(impl->ssl_ctx);
        impl->ssl_ctx = NULL;
    }
#elif defined(ALICEHUB_SYNC_TLS_MBEDTLS)
    if (impl->tls_inited) {
        mbedtls_ssl_session_free(&impl->saved_session);
        mbedtls_x509_crt_free(&impl->cacert);
        mbedtls_ssl_config_free(&impl->ssl_conf);
        mbedtls_ctr_drbg_free(&impl->drbg);
        mbedtls_entropy_free(&impl->entropy);
        impl->tls_inited = false;
    }
#else
    (void)impl;
#endif
}

#ifdef ALICEHUB_SYNC_TLS_MBEDTLS
static int mbedtls_bio_send(void *ctx, const unsigned char *buf, size_t len)
{
    alice_socket_t fd = *(alice_socket_t *)ctx;
    int rc = (int)send(fd, (const char *)buf, (int)len, 0);
    if (rc < 0)
        return MBEDTLS_ERR_NET_SEND_FAILED;
    return rc;
}

static int mbedtls_bio_recv(void *ctx, unsigned char *buf, size_t len)
{
    alice_socket_t fd = *(alice_socket_t *)ctx;
    int rc = (int)recv(fd, (char *)buf, (int)len, 0);
    if (rc < 0)
        return MBEDTLS_ERR_NET_RECV_FAILED;
    return rc;
}

#ifdef __APPLE__
static bool ftp_verify_apple_trust(FtpImpl *impl, mbedtls_ssl_context *ssl, char *err, size_t err_cap)
{
    const mbedtls_x509_crt *peer = mbedtls_ssl_get_peer_cert(ssl);
    if (!peer) {
        alice_sync_set_err(err, err_cap, "FTPS server did not present a TLS certificate");
        return false;
    }
    CFMutableArrayRef certs = CFArrayCreateMutable(kCFAllocatorDefault, 0, &kCFTypeArrayCallBacks);
    if (!certs) {
        alice_sync_set_err(err, err_cap, "FTPS certificate allocation failed");
        return false;
    }
    for (const mbedtls_x509_crt *c = peer; c != NULL; c = c->next) {
        CFDataRef der = CFDataCreate(kCFAllocatorDefault, c->raw.p, (CFIndex)c->raw.len);
        if (der) {
            SecCertificateRef sec_cert = SecCertificateCreateWithData(kCFAllocatorDefault, der);
            CFRelease(der);
            if (sec_cert) {
                CFArrayAppendValue(certs, sec_cert);
                CFRelease(sec_cert);
            }
        }
    }
    if (CFArrayGetCount(certs) == 0) {
        CFRelease(certs);
        alice_sync_set_err(err, err_cap, "FTPS server certificate could not be parsed");
        return false;
    }
    CFStringRef host_cf = CFStringCreateWithCString(kCFAllocatorDefault, impl->host, kCFStringEncodingUTF8);
    SecPolicyRef policy = SecPolicyCreateSSL(true, host_cf);
    if (host_cf)
        CFRelease(host_cf);
    if (!policy) {
        CFRelease(certs);
        alice_sync_set_err(err, err_cap, "FTPS SSL trust policy creation failed");
        return false;
    }
    SecTrustRef trust = NULL;
    OSStatus status = SecTrustCreateWithCertificates(certs, policy, &trust);
    CFRelease(policy);
    CFRelease(certs);
    if (status != errSecSuccess || !trust) {
        alice_sync_set_err(err, err_cap, "FTPS trust evaluation init failed (%d)", (int)status);
        return false;
    }
    CFErrorRef cf_err = NULL;
    bool ok = SecTrustEvaluateWithError(trust, &cf_err);
    CFRelease(trust);
    if (!ok) {
        char reason[160] = {0};
        if (cf_err) {
            CFStringRef desc = CFErrorCopyDescription(cf_err);
            if (desc) {
                (void)CFStringGetCString(desc, reason, (CFIndex)sizeof(reason), kCFStringEncodingUTF8);
                CFRelease(desc);
            }
            CFRelease(cf_err);
        }
        alice_sync_set_err(err, err_cap, "FTPS TLS certificate verification failed: %s",
                           reason[0] ? reason : "untrusted certificate");
        return false;
    }
    if (cf_err)
        CFRelease(cf_err);
    return true;
}
#endif
#endif

static bool ftp_stream_upgrade_tls(FtpImpl *impl, FtpStream *st, bool reuse_ctrl_session, char *err, size_t err_cap)
{
#ifdef ALICEHUB_SYNC_TLS_OPENSSL
    SSL *ssl = SSL_new(impl->ssl_ctx);
    if (!ssl) {
        alice_sync_set_err(err, err_cap, "FTPS SSL_new failed");
        return false;
    }
    SSL_set_fd(ssl, (int)st->fd);
    SSL_set_tlsext_host_name(ssl, impl->host);
    if (!impl->tls_insecure) {
        X509_VERIFY_PARAM *param = SSL_get0_param(ssl);
        X509_VERIFY_PARAM_set_hostflags(param, X509_CHECK_FLAG_NO_PARTIAL_WILDCARDS);
        if (!X509_VERIFY_PARAM_set1_ip_asc(param, impl->host))
            X509_VERIFY_PARAM_set1_host(param, impl->host, 0);
    }
    if (reuse_ctrl_session && impl->ctrl.ssl) {
        SSL_SESSION *cur = SSL_get1_session(impl->ctrl.ssl);
        if (cur) {
            SSL_set_session(ssl, cur);
            SSL_SESSION_free(cur);
        }
    }
    if (SSL_connect(ssl) != 1) {
        unsigned long e = ERR_get_error();
        char ebuf[160] = {0};
        ERR_error_string_n(e, ebuf, sizeof(ebuf));
        alice_sync_set_err(err, err_cap, "FTPS TLS handshake failed: %s", ebuf[0] ? ebuf : "certificate or protocol error");
        SSL_free(ssl);
        return false;
    }
    st->ssl = ssl;
    st->use_tls = true;
    return true;
#elif defined(ALICEHUB_SYNC_TLS_MBEDTLS)
    mbedtls_ssl_init(&st->ssl);
    st->ssl_inited = true;
    int rc = mbedtls_ssl_setup(&st->ssl, &impl->ssl_conf);
    if (rc != 0) {
        alice_sync_set_err(err, err_cap, "FTPS TLS setup failed (%d)", rc);
        return false;
    }
    (void)mbedtls_ssl_set_hostname(&st->ssl, impl->host);
    mbedtls_ssl_set_bio(&st->ssl, &st->fd, mbedtls_bio_send, mbedtls_bio_recv, NULL);
    if (reuse_ctrl_session && impl->has_saved_session)
        (void)mbedtls_ssl_set_session(&st->ssl, &impl->saved_session);
    while ((rc = mbedtls_ssl_handshake(&st->ssl)) != 0) {
        if (rc != MBEDTLS_ERR_SSL_WANT_READ && rc != MBEDTLS_ERR_SSL_WANT_WRITE) {
            char ebuf[128] = {0};
            mbedtls_strerror(rc, ebuf, sizeof(ebuf));
            alice_sync_set_err(err, err_cap, "FTPS TLS handshake failed: %s", ebuf);
            return false;
        }
    }
#ifdef __APPLE__
    if (!impl->tls_insecure && !ftp_verify_apple_trust(impl, &st->ssl, err, err_cap)) {
        mbedtls_ssl_free(&st->ssl);
        st->ssl_inited = false;
        return false;
    }
#endif
    if (!reuse_ctrl_session) {
        mbedtls_ssl_session_free(&impl->saved_session);
        mbedtls_ssl_session_init(&impl->saved_session);
        impl->has_saved_session = (mbedtls_ssl_get_session(&st->ssl, &impl->saved_session) == 0);
    }
    st->use_tls = true;
    return true;
#else
    (void)impl;
    (void)st;
    (void)reuse_ctrl_session;
    alice_sync_set_err(err, err_cap, "FTPS TLS unavailable");
    return false;
#endif
}

static void ftp_stream_close(FtpStream *st)
{
    if (!st)
        return;
#ifdef ALICEHUB_SYNC_TLS_OPENSSL
    if (st->ssl) {
        SSL_shutdown(st->ssl);
        SSL_free(st->ssl);
        st->ssl = NULL;
    }
#elif defined(ALICEHUB_SYNC_TLS_MBEDTLS)
    if (st->ssl_inited) {
        mbedtls_ssl_close_notify(&st->ssl);
        mbedtls_ssl_free(&st->ssl);
        st->ssl_inited = false;
    }
#endif
    st->use_tls = false;
    if (st->fd != ALICE_INVALID_SOCKET) {
        alice_sync_socket_close(st->fd);
        st->fd = ALICE_INVALID_SOCKET;
    }
}

static ssize_t ftp_stream_read(FtpStream *st, void *buf, size_t len)
{
    if (st->use_tls) {
#ifdef ALICEHUB_SYNC_TLS_OPENSSL
        return SSL_read(st->ssl, buf, (int)len);
#elif defined(ALICEHUB_SYNC_TLS_MBEDTLS)
        int rc;
        do {
            rc = mbedtls_ssl_read(&st->ssl, (unsigned char *)buf, len);
        } while (rc == MBEDTLS_ERR_SSL_WANT_READ || rc == MBEDTLS_ERR_SSL_WANT_WRITE);
        if (rc == MBEDTLS_ERR_SSL_PEER_CLOSE_NOTIFY)
            return 0;
        return rc;
#endif
    }
    return recv(st->fd, (char *)buf, (int)len, 0);
}

static bool ftp_stream_write_all(FtpStream *st, const void *buf, size_t len,
                                 AliceSyncCancelFn cancel_fn, void *cancel_ctx)
{
    const unsigned char *p = (const unsigned char *)buf;
    size_t off = 0;
    while (off < len) {
        if (alice_sync_is_cancelled(cancel_fn, cancel_ctx))
            return false;
        size_t chunk = len - off;
        if (chunk > 32768) chunk = 32768;
        ssize_t n;
        if (st->use_tls) {
#ifdef ALICEHUB_SYNC_TLS_OPENSSL
            n = SSL_write(st->ssl, p + off, (int)chunk);
#elif defined(ALICEHUB_SYNC_TLS_MBEDTLS)
            int rc;
            do {
                rc = mbedtls_ssl_write(&st->ssl, p + off, chunk);
            } while (rc == MBEDTLS_ERR_SSL_WANT_READ || rc == MBEDTLS_ERR_SSL_WANT_WRITE);
            n = rc;
#else
            return false;
#endif
        } else {
            n = send(st->fd, (const char *)(p + off), (int)chunk, 0);
        }
        if (n <= 0)
            return false;
        off += (size_t)n;
    }
    return true;
}

/* ---------------- FTP Control Channel Helpers ---------------- */

static bool ftp_read_line(FtpImpl *impl, char *line, size_t cap,
                          AliceSyncCancelFn cancel_fn, void *cancel_ctx)
{
    size_t out = 0;
    for (;;) {
        while (impl->rpos < impl->rlen) {
            char c = impl->rbuf[impl->rpos++];
            if (c == '\n') {
                if (out > 0 && line[out - 1] == '\r')
                    --out;
                line[out] = '\0';
                return true;
            }
            if (out + 1 < cap)
                line[out++] = c;
        }
        if (alice_sync_is_cancelled(cancel_fn, cancel_ctx))
            return false;
        impl->rpos = 0;
        impl->rlen = 0;
        ssize_t n = ftp_stream_read(&impl->ctrl, impl->rbuf, sizeof(impl->rbuf));
        if (n <= 0)
            return false;
        impl->rlen = (size_t)n;
    }
}

static int ftp_read_reply(FtpImpl *impl, char *msg_out, size_t msg_cap,
                          AliceSyncCancelFn cancel_fn, void *cancel_ctx)
{
    if (msg_out && msg_cap > 0)
        msg_out[0] = '\0';
    char line[1024];
    if (!ftp_read_line(impl, line, sizeof(line), cancel_fn, cancel_ctx))
        return -1;
    if (!isdigit((unsigned char)line[0]) || !isdigit((unsigned char)line[1]) || !isdigit((unsigned char)line[2]))
        return -1;
    int code = (line[0] - '0') * 100 + (line[1] - '0') * 10 + (line[2] - '0');
    if (msg_out && msg_cap > 0)
        snprintf(msg_out, msg_cap, "%s", line);
    if (line[3] == '-') {
        char prefix[16];
        snprintf(prefix, sizeof(prefix), "%03d ", code);
        for (;;) {
            if (!ftp_read_line(impl, line, sizeof(line), cancel_fn, cancel_ctx))
                return -1;
            if (!strncmp(line, prefix, 4)) {
                if (msg_out && msg_cap > 0 && !msg_out[0])
                    snprintf(msg_out, msg_cap, "%s", line);
                break;
            }
            /* Append intermediate line (e.g. MLST fact line) if space allows */
            if (msg_out && msg_cap > 0) {
                size_t cur = strlen(msg_out);
                if (cur + 2 < msg_cap)
                    snprintf(msg_out + cur, msg_cap - cur, "\n%s", line);
            }
        }
    }
    return code;
}

static int ftp_cmd(FtpImpl *impl, const char *cmd, char *reply, size_t reply_cap,
                   AliceSyncCancelFn cancel_fn, void *cancel_ctx)
{
    if (alice_sync_has_crlf(cmd))
        return -1;
    char wire[1280];
    int n = snprintf(wire, sizeof(wire), "%s\r\n", cmd);
    if (n <= 0 || (size_t)n >= sizeof(wire))
        return -1;
    if (!ftp_stream_write_all(&impl->ctrl, wire, (size_t)n, cancel_fn, cancel_ctx))
        return -1;
    return ftp_read_reply(impl, reply, reply_cap, cancel_fn, cancel_ctx);
}

static bool ftp_build_path(const FtpImpl *impl, const char *rel, char *out, size_t cap)
{
    return alice_sync_join_rel(impl->base_dir, rel, true, out, cap);
}

static bool ftp_open_data(AliceSyncSession *sess, FtpStream *data,
                          AliceSyncCancelFn cancel_fn, void *cancel_ctx,
                          char *err, size_t err_cap)
{
    FtpImpl *impl = (FtpImpl *)sess->impl;
    memset(data, 0, sizeof(*data));
    data->fd = ALICE_INVALID_SOCKET;

    int port = 0;
    char reply[512];
    int code = ftp_cmd(impl, "EPSV", reply, sizeof(reply), cancel_fn, cancel_ctx);
    if (code == 229) {
        const char *lp = strchr(reply, '(');
        const char *rp = lp ? strchr(lp + 1, ')') : NULL;
        if (lp && rp && (rp - lp) >= 5) {
            char delim = lp[1];
            const char *p = lp + 2;
            int seen = 0;
            while (p < rp && seen < 2) {
                if (*p == delim) seen++;
                ++p;
            }
            if (seen == 2 && p < rp) {
                port = atoi(p);
            }
        }
    }
    if (port <= 0 || port > 65535) {
        code = ftp_cmd(impl, "PASV", reply, sizeof(reply), cancel_fn, cancel_ctx);
        if (code != 227) {
            alice_sync_set_err(err, err_cap, "FTP passive mode failed (%d): %s", code, reply);
            return false;
        }
        const char *lp = strchr(reply, '(');
        int h1, h2, h3, h4, p1, p2;
        if (!lp || sscanf(lp + 1, "%d,%d,%d,%d,%d,%d", &h1, &h2, &h3, &h4, &p1, &p2) != 6) {
            alice_sync_set_err(err, err_cap, "Malformed FTP PASV reply");
            return false;
        }
        port = p1 * 256 + p2;
    }
    if (port <= 0 || port > 65535) {
        alice_sync_set_err(err, err_cap, "Invalid FTP passive data port");
        return false;
    }

    const char *target = impl->peer_ip[0] ? impl->peer_ip : impl->host;
    data->fd = alice_sync_tcp_connect(target, port, sess->timeout_ms,
                                      cancel_fn, cancel_ctx, NULL, 0, err, err_cap);
    if (data->fd == ALICE_INVALID_SOCKET)
        return false;
    return true;
}

static bool ftp_upgrade_data_tls(FtpImpl *impl, FtpStream *data, char *err, size_t err_cap)
{
    if (impl->tls_mode == FTP_TLS_NONE)
        return true;
    return ftp_stream_upgrade_tls(impl, data, true, err, err_cap);
}

/* ---------------- MLSD / LIST Parsers ---------------- */

static int64_t parse_ftp_timestamp(const char *s)
{
    if (!s || strlen(s) < 14)
        return 0;
    for (int i = 0; i < 14; ++i) {
        if (!isdigit((unsigned char)s[i]))
            return 0;
    }
    struct tm t;
    memset(&t, 0, sizeof(t));
    char buf[5];
    memcpy(buf, s, 4); buf[4] = '\0'; t.tm_year = atoi(buf) - 1900;
    memcpy(buf, s + 4, 2); buf[2] = '\0'; t.tm_mon = atoi(buf) - 1;
    memcpy(buf, s + 6, 2); buf[2] = '\0'; t.tm_mday = atoi(buf);
    memcpy(buf, s + 8, 2); buf[2] = '\0'; t.tm_hour = atoi(buf);
    memcpy(buf, s + 10, 2); buf[2] = '\0'; t.tm_min = atoi(buf);
    memcpy(buf, s + 12, 2); buf[2] = '\0'; t.tm_sec = atoi(buf);
#ifdef _WIN32
    return (int64_t)_mkgmtime(&t);
#else
    return (int64_t)timegm(&t);
#endif
}

static bool parse_mlsd_line(const char *line, const char *parent_rel, AliceSyncEntry *out)
{
    const char *sp = strchr(line, ' ');
    if (!sp || !sp[1])
        return false;
    const char *name = sp + 1;
    if (!alice_sync_is_safe_segment(name))
        return false;

    bool is_dir = false;
    bool is_file = false;
    int64_t size = -1;
    int64_t mtime = 0;

    const char *p = line;
    while (p < sp) {
        const char *semi = memchr(p, ';', (size_t)(sp - p));
        const char *end = semi ? semi : sp;
        const char *eq = memchr(p, '=', (size_t)(end - p));
        if (eq && eq > p) {
            size_t klen = (size_t)(eq - p);
            const char *val = eq + 1;
            size_t vlen = (size_t)(end - val);
            if (klen == 4 && !alice_sync_strncasecmp(p, "type", 4)) {
                if ((vlen == 3 && !alice_sync_strncasecmp(val, "dir", 3)) ||
                    (vlen == 4 && !alice_sync_strncasecmp(val, "cdir", 4)) ||
                    (vlen == 4 && !alice_sync_strncasecmp(val, "pdir", 4))) {
                    if (vlen == 3) is_dir = true;
                    else return false; /* skip cdir/pdir */
                } else if (vlen == 4 && !alice_sync_strncasecmp(val, "file", 4)) {
                    is_file = true;
                } else {
                    return false; /* skip symlinks/special */
                }
            } else if (klen == 4 && !alice_sync_strncasecmp(p, "size", 4) && vlen > 0 && vlen < 32) {
                char sbuf[32];
                memcpy(sbuf, val, vlen);
                sbuf[vlen] = '\0';
                size = strtoll(sbuf, NULL, 10);
            } else if (klen == 6 && !alice_sync_strncasecmp(p, "modify", 6) && vlen >= 14 && vlen < 32) {
                char mbuf[32];
                memcpy(mbuf, val, vlen);
                mbuf[vlen] = '\0';
                mtime = parse_ftp_timestamp(mbuf);
            }
        }
        p = semi ? semi + 1 : sp;
    }

    if (!is_dir && !is_file)
        return false;

    memset(out, 0, sizeof(*out));
    if ((size_t)snprintf(out->name, sizeof(out->name), "%s", name) >= sizeof(out->name))
        return false;
    int n = (parent_rel && *parent_rel)
        ? snprintf(out->rel_path, sizeof(out->rel_path), "%s/%s", parent_rel, name)
        : snprintf(out->rel_path, sizeof(out->rel_path), "%s", name);
    if (n < 0 || (size_t)n >= sizeof(out->rel_path))
        return false;
    out->is_dir = is_dir;
    out->size = is_dir ? -1 : size;
    out->mtime_sec = mtime;
    if (!is_dir)
        alice_sync_format_meta_tag(out->mtime_sec, out->size, out->meta_tag);
    return true;
}

static bool parse_list_line(const char *line, const char *parent_rel, AliceSyncEntry *out)
{
    if (!line || !*line)
        return false;
    /* Unix ls -l format: drwxr-xr-x 2 user group 4096 Jan 01 12:00 name */
    if ((line[0] == '-' || line[0] == 'd' || line[0] == 'l') && strlen(line) > 30) {
        if (line[0] == 'l')
            return false; /* skip symlinks */
        bool is_dir = (line[0] == 'd');
        const char *p = line;
        char toks[8][64];
        int nt = 0;
        while (*p && nt < 8) {
            while (*p == ' ' || *p == '\t') ++p;
            if (!*p) break;
            const char *start = p;
            while (*p && *p != ' ' && *p != '\t') ++p;
            size_t len = (size_t)(p - start);
            if (len >= sizeof(toks[0])) len = sizeof(toks[0]) - 1;
            memcpy(toks[nt], start, len);
            toks[nt][len] = '\0';
            nt++;
        }
        if (nt < 8)
            return false;
        while (*p == ' ' || *p == '\t') ++p;
        if (!*p || !alice_sync_is_safe_segment(p))
            return false;

        int64_t size = -1;
        if (!is_dir && toks[4][0] && isdigit((unsigned char)toks[4][0]))
            size = strtoll(toks[4], NULL, 10);

        memset(out, 0, sizeof(*out));
        if ((size_t)snprintf(out->name, sizeof(out->name), "%s", p) >= sizeof(out->name))
            return false;
        int n = (parent_rel && *parent_rel)
            ? snprintf(out->rel_path, sizeof(out->rel_path), "%s/%s", parent_rel, p)
            : snprintf(out->rel_path, sizeof(out->rel_path), "%s", p);
        if (n < 0 || (size_t)n >= sizeof(out->rel_path))
            return false;
        out->is_dir = is_dir;
        out->size = is_dir ? -1 : size;
        out->mtime_sec = 0;
        if (!is_dir && size >= 0)
            alice_sync_format_meta_tag(0, size, out->meta_tag);
        return true;
    }

    /* DOS/Windows IIS format: 01-02-25  12:34PM       <DIR>          name */
    if (isdigit((unsigned char)line[0]) && isdigit((unsigned char)line[1]) && line[2] == '-') {
        const char *p = line;
        for (int skip = 0; skip < 2; ++skip) {
            while (*p && *p != ' ' && *p != '\t') ++p;
            while (*p == ' ' || *p == '\t') ++p;
        }
        if (!*p) return false;
        bool is_dir = false;
        int64_t size = -1;
        if (!alice_sync_strncasecmp(p, "<DIR>", 5)) {
            is_dir = true;
            p += 5;
        } else if (isdigit((unsigned char)*p)) {
            size = strtoll(p, (char **)&p, 10);
        } else {
            return false;
        }
        while (*p == ' ' || *p == '\t') ++p;
        if (!*p || !alice_sync_is_safe_segment(p))
            return false;
        memset(out, 0, sizeof(*out));
        if ((size_t)snprintf(out->name, sizeof(out->name), "%s", p) >= sizeof(out->name))
            return false;
        int n = (parent_rel && *parent_rel)
            ? snprintf(out->rel_path, sizeof(out->rel_path), "%s/%s", parent_rel, p)
            : snprintf(out->rel_path, sizeof(out->rel_path), "%s", p);
        if (n < 0 || (size_t)n >= sizeof(out->rel_path))
            return false;
        out->is_dir = is_dir;
        out->size = is_dir ? -1 : size;
        if (!is_dir && size >= 0)
            alice_sync_format_meta_tag(0, size, out->meta_tag);
        return true;
    }
    return false;
}

/* ---------------- FTP Vtable Operations ---------------- */

static void ftp_close(AliceSyncSession *sess)
{
    FtpImpl *impl = (FtpImpl *)sess->impl;
    if (!impl)
        return;
    if (impl->ctrl.fd != ALICE_INVALID_SOCKET) {
        char reply[128];
        (void)ftp_cmd(impl, "QUIT", reply, sizeof(reply), NULL, NULL);
    }
    ftp_stream_close(&impl->ctrl);
    ftp_tls_ctx_free(impl);
    free(impl);
    sess->impl = NULL;
}

static AliceSyncResult ftp_read_data_all(FtpStream *data, size_t max_bytes,
                                         unsigned char **out_data, size_t *out_len,
                                         AliceSyncCancelFn cancel_fn, void *cancel_ctx,
                                         char *err, size_t err_cap)
{
    size_t cap = 4096;
    unsigned char *buf = malloc(cap + 1);
    if (!buf) {
        alice_sync_set_err(err, err_cap, "Out of memory");
        return ALICE_SYNC_ERR_IO;
    }
    size_t total = 0;
    for (;;) {
        if (alice_sync_is_cancelled(cancel_fn, cancel_ctx)) {
            free(buf);
            alice_sync_set_err(err, err_cap, "Sync cancelled");
            return ALICE_SYNC_ERR_CANCELLED;
        }
        if (total == cap) {
            if (total >= max_bytes) {
                char probe = 0;
                ssize_t pr = ftp_stream_read(data, &probe, 1);
                if (pr > 0) {
                    free(buf);
                    alice_sync_set_err(err, err_cap, "Remote file exceeds size limit");
                    return ALICE_SYNC_ERR_TOO_LARGE;
                }
                break;
            }
            size_t next_cap = cap * 2;
            if (next_cap > max_bytes) next_cap = max_bytes;
            unsigned char *nb = realloc(buf, next_cap + 1);
            if (!nb) {
                free(buf);
                alice_sync_set_err(err, err_cap, "Out of memory");
                return ALICE_SYNC_ERR_IO;
            }
            buf = nb;
            cap = next_cap;
        }
        size_t want = cap - total;
        if (want > 32768) want = 32768;
        ssize_t n = ftp_stream_read(data, buf + total, want);
        if (n < 0) {
            free(buf);
            alice_sync_set_err(err, err_cap, "FTP data read error");
            return ALICE_SYNC_ERR_IO;
        }
        if (n == 0)
            break;
        total += (size_t)n;
    }
    buf[total] = '\0';
    *out_data = buf;
    *out_len = total;
    return ALICE_SYNC_OK;
}

static AliceSyncResult ftp_list_dir(AliceSyncSession *sess,
                                    const char *rel_dir,
                                    const char *parent_rel,
                                    AliceSyncEntryList *out,
                                    AliceSyncCancelFn cancel_fn,
                                    void *cancel_ctx,
                                    char *err,
                                    size_t err_cap)
{
    FtpImpl *impl = (FtpImpl *)sess->impl;
    char path[ALICE_SYNC_REL_SIZE + ALICE_SYNC_PATH_SIZE];
    if (!ftp_build_path(impl, rel_dir, path, sizeof(path))) {
        alice_sync_set_err(err, err_cap, "FTP path too long");
        return ALICE_SYNC_ERR_INVALID;
    }

    /* Verify directory exists via CWD so 550 reliably maps to NOT_FOUND */
    char cmd[1024], reply[512];
    snprintf(cmd, sizeof(cmd), "CWD %s", path);
    int cwd_code = ftp_cmd(impl, cmd, reply, sizeof(reply), cancel_fn, cancel_ctx);
    if (cwd_code == 550 || cwd_code == 553)
        return ALICE_SYNC_ERR_NOT_FOUND;
    if (cwd_code != 250) {
        alice_sync_set_err(err, err_cap, "FTP CWD failed (%d): %s", cwd_code, reply);
        return cwd_code == 530 ? ALICE_SYNC_ERR_AUTH : ALICE_SYNC_ERR_IO;
    }

    bool use_mlsd = impl->has_mlsd;
    for (int attempt = 0; attempt < 2; ++attempt) {
        FtpStream data;
        if (!ftp_open_data(sess, &data, cancel_fn, cancel_ctx, err, err_cap))
            return alice_sync_is_cancelled(cancel_fn, cancel_ctx) ? ALICE_SYNC_ERR_CANCELLED : ALICE_SYNC_ERR_IO;

        int code = ftp_cmd(impl, use_mlsd ? "MLSD" : "LIST", reply, sizeof(reply), cancel_fn, cancel_ctx);
        if (code != 125 && code != 150) {
            ftp_stream_close(&data);
            if (use_mlsd && (code == 500 || code == 501 || code == 502 || code == 504)) {
                impl->has_mlsd = false;
                use_mlsd = false;
                continue;
            }
            if (code == 550)
                return ALICE_SYNC_ERR_NOT_FOUND;
            alice_sync_set_err(err, err_cap, "FTP listing failed (%d): %s", code, reply);
            return ALICE_SYNC_ERR_IO;
        }
        if (!ftp_upgrade_data_tls(impl, &data, err, err_cap)) {
            ftp_stream_close(&data);
            (void)ftp_read_reply(impl, reply, sizeof(reply), NULL, NULL);
            return ALICE_SYNC_ERR_IO;
        }

        unsigned char *raw = NULL;
        size_t raw_len = 0;
        AliceSyncResult rc = ftp_read_data_all(&data, 4u * 1024u * 1024u, &raw, &raw_len,
                                               cancel_fn, cancel_ctx, err, err_cap);
        ftp_stream_close(&data);
        int fin = ftp_read_reply(impl, reply, sizeof(reply), cancel_fn, cancel_ctx);
        if (rc != ALICE_SYNC_OK) {
            free(raw);
            return rc;
        }
        if (fin != 226 && fin != 250) {
            free(raw);
            alice_sync_set_err(err, err_cap, "FTP listing transfer failed (%d): %s", fin, reply);
            return ALICE_SYNC_ERR_IO;
        }

        char *cursor = (char *)raw;
        while (cursor && *cursor) {
            char *nl = strchr(cursor, '\n');
            if (nl) *nl = '\0';
            size_t llen = strlen(cursor);
            if (llen > 0 && cursor[llen - 1] == '\r')
                cursor[--llen] = '\0';
            if (llen > 0) {
                AliceSyncEntry entry;
                bool ok = use_mlsd
                    ? parse_mlsd_line(cursor, parent_rel, &entry)
                    : parse_list_line(cursor, parent_rel, &entry);
                if (ok && !alice_sync_entry_list_push(out, &entry)) {
                    free(raw);
                    alice_sync_entry_list_free(out);
                    alice_sync_set_err(err, err_cap, "Out of memory");
                    return ALICE_SYNC_ERR_IO;
                }
            }
            cursor = nl ? nl + 1 : NULL;
        }
        free(raw);
        return ALICE_SYNC_OK;
    }

    alice_sync_set_err(err, err_cap, "FTP directory listing unsupported");
    return ALICE_SYNC_ERR_IO;
}

static AliceSyncResult ftp_stat_file(AliceSyncSession *sess,
                                     const char *rel_path,
                                     AliceSyncEntry *out,
                                     AliceSyncCancelFn cancel_fn,
                                     void *cancel_ctx,
                                     char *err,
                                     size_t err_cap)
{
    FtpImpl *impl = (FtpImpl *)sess->impl;
    char path[ALICE_SYNC_REL_SIZE + ALICE_SYNC_PATH_SIZE];
    if (!ftp_build_path(impl, rel_path, path, sizeof(path))) {
        alice_sync_set_err(err, err_cap, "FTP path too long");
        return ALICE_SYNC_ERR_INVALID;
    }

    const char *slash = strrchr(rel_path, '/');
    const char *leaf = slash ? slash + 1 : rel_path;
    char cmd[1024], reply[1024];

    if (impl->has_mlst) {
        snprintf(cmd, sizeof(cmd), "MLST %s", path);
        int code = ftp_cmd(impl, cmd, reply, sizeof(reply), cancel_fn, cancel_ctx);
        if (code == 250) {
            const char *nl = strchr(reply, '\n');
            if (nl) {
                const char *fact = nl + 1;
                while (*fact == ' ') ++fact;
                char fline[512];
                const char *end = strchr(fact, '\n');
                size_t flen = end ? (size_t)(end - fact) : strlen(fact);
                if (flen >= sizeof(fline)) flen = sizeof(fline) - 1;
                memcpy(fline, fact, flen);
                fline[flen] = '\0';
                /* Extract size/modify/type from MLST fact line */
                bool is_dir = false;
                int64_t size = -1, mtime = 0;
                const char *sp = strchr(fline, ' ');
                const char *limit = sp ? sp : (fline + flen);
                const char *p = fline;
                while (p < limit) {
                    const char *semi = memchr(p, ';', (size_t)(limit - p));
                    const char *seg_end = semi ? semi : limit;
                    const char *eq = memchr(p, '=', (size_t)(seg_end - p));
                    if (eq && eq > p) {
                        size_t kl = (size_t)(eq - p);
                        const char *v = eq + 1;
                        size_t vl = (size_t)(seg_end - v);
                        if (kl == 4 && !alice_sync_strncasecmp(p, "type", 4) && vl == 3 && !alice_sync_strncasecmp(v, "dir", 3))
                            is_dir = true;
                        else if (kl == 4 && !alice_sync_strncasecmp(p, "size", 4) && vl > 0 && vl < 32) {
                            char sb[32]; memcpy(sb, v, vl); sb[vl] = '\0'; size = strtoll(sb, NULL, 10);
                        } else if (kl == 6 && !alice_sync_strncasecmp(p, "modify", 6) && vl >= 14 && vl < 32) {
                            char mb[32]; memcpy(mb, v, vl); mb[vl] = '\0'; mtime = parse_ftp_timestamp(mb);
                        }
                    }
                    p = semi ? semi + 1 : limit;
                }
                snprintf(out->name, sizeof(out->name), "%s", leaf);
                snprintf(out->rel_path, sizeof(out->rel_path), "%s", rel_path);
                out->is_dir = is_dir;
                out->size = is_dir ? -1 : size;
                out->mtime_sec = mtime;
                if (!is_dir)
                    alice_sync_format_meta_tag(out->mtime_sec, out->size, out->meta_tag);
                return ALICE_SYNC_OK;
            }
        } else if (code == 550) {
            return ALICE_SYNC_ERR_NOT_FOUND;
        } else if (code == 500 || code == 501 || code == 502) {
            impl->has_mlst = false;
        }
    }

    /* Fallback: SIZE + MDTM */
    snprintf(cmd, sizeof(cmd), "SIZE %s", path);
    int scode = ftp_cmd(impl, cmd, reply, sizeof(reply), cancel_fn, cancel_ctx);
    if (scode == 213) {
        int64_t size = strtoll(reply + 4, NULL, 10);
        int64_t mtime = 0;
        snprintf(cmd, sizeof(cmd), "MDTM %s", path);
        int mcode = ftp_cmd(impl, cmd, reply, sizeof(reply), cancel_fn, cancel_ctx);
        if (mcode == 213 && strlen(reply) >= 18)
            mtime = parse_ftp_timestamp(reply + 4);
        snprintf(out->name, sizeof(out->name), "%s", leaf);
        snprintf(out->rel_path, sizeof(out->rel_path), "%s", rel_path);
        out->is_dir = false;
        out->size = size;
        out->mtime_sec = mtime;
        alice_sync_format_meta_tag(out->mtime_sec, out->size, out->meta_tag);
        return ALICE_SYNC_OK;
    }
    if (scode == 550)
        return ALICE_SYNC_ERR_NOT_FOUND;

    /* Final fallback: list parent directory */
    char parent_dir[ALICE_SYNC_REL_SIZE] = {0};
    if (slash) {
        size_t plen = (size_t)(slash - rel_path);
        if (plen < sizeof(parent_dir)) {
            memcpy(parent_dir, rel_path, plen);
            parent_dir[plen] = '\0';
        }
    }
    AliceSyncEntryList list = {0};
    AliceSyncResult lrc = ftp_list_dir(sess, parent_dir, parent_dir, &list, cancel_fn, cancel_ctx, err, err_cap);
    if (lrc != ALICE_SYNC_OK)
        return lrc;
    for (size_t i = 0; i < list.count; ++i) {
        if (!strcmp(list.items[i].name, leaf)) {
            *out = list.items[i];
            alice_sync_entry_list_free(&list);
            return ALICE_SYNC_OK;
        }
    }
    alice_sync_entry_list_free(&list);
    return ALICE_SYNC_ERR_NOT_FOUND;
}

static AliceSyncResult ftp_mkdir_one(AliceSyncSession *sess,
                                     const char *rel_dir,
                                     AliceSyncCancelFn cancel_fn,
                                     void *cancel_ctx,
                                     char *err,
                                     size_t err_cap)
{
    FtpImpl *impl = (FtpImpl *)sess->impl;
    char path[ALICE_SYNC_REL_SIZE + ALICE_SYNC_PATH_SIZE];
    if (!ftp_build_path(impl, rel_dir, path, sizeof(path))) {
        alice_sync_set_err(err, err_cap, "FTP path too long");
        return ALICE_SYNC_ERR_INVALID;
    }

    char cmd[1024], reply[512];
    snprintf(cmd, sizeof(cmd), "MKD %s", path);
    int code = ftp_cmd(impl, cmd, reply, sizeof(reply), cancel_fn, cancel_ctx);
    if (code == 257 || code == 250 || code == 200)
        return ALICE_SYNC_OK;

    /* Probe via CWD in case directory already exists (typically 550/521) */
    snprintf(cmd, sizeof(cmd), "CWD %s", path);
    int cwd = ftp_cmd(impl, cmd, reply, sizeof(reply), cancel_fn, cancel_ctx);
    if (cwd == 250)
        return ALICE_SYNC_OK;

    alice_sync_set_err(err, err_cap, "FTP MKD failed (%d): %s", code, reply);
    return code == 530 ? ALICE_SYNC_ERR_AUTH : ALICE_SYNC_ERR_IO;
}

static AliceSyncResult ftp_download(AliceSyncSession *sess,
                                    const char *rel_path,
                                    size_t max_bytes,
                                    unsigned char **out_data,
                                    size_t *out_len,
                                    AliceSyncCancelFn cancel_fn,
                                    void *cancel_ctx,
                                    char *err,
                                    size_t err_cap)
{
    FtpImpl *impl = (FtpImpl *)sess->impl;
    char path[ALICE_SYNC_REL_SIZE + ALICE_SYNC_PATH_SIZE];
    if (!ftp_build_path(impl, rel_path, path, sizeof(path))) {
        alice_sync_set_err(err, err_cap, "FTP path too long");
        return ALICE_SYNC_ERR_INVALID;
    }

    FtpStream data;
    if (!ftp_open_data(sess, &data, cancel_fn, cancel_ctx, err, err_cap))
        return alice_sync_is_cancelled(cancel_fn, cancel_ctx) ? ALICE_SYNC_ERR_CANCELLED : ALICE_SYNC_ERR_IO;

    char cmd[1024], reply[512];
    snprintf(cmd, sizeof(cmd), "RETR %s", path);
    int code = ftp_cmd(impl, cmd, reply, sizeof(reply), cancel_fn, cancel_ctx);
    if (code != 125 && code != 150) {
        ftp_stream_close(&data);
        if (code == 550)
            return ALICE_SYNC_ERR_NOT_FOUND;
        alice_sync_set_err(err, err_cap, "FTP RETR failed (%d): %s", code, reply);
        return ALICE_SYNC_ERR_IO;
    }
    if (!ftp_upgrade_data_tls(impl, &data, err, err_cap)) {
        ftp_stream_close(&data);
        (void)ftp_read_reply(impl, reply, sizeof(reply), NULL, NULL);
        return ALICE_SYNC_ERR_IO;
    }

    AliceSyncResult rc = ftp_read_data_all(&data, max_bytes, out_data, out_len,
                                           cancel_fn, cancel_ctx, err, err_cap);
    ftp_stream_close(&data);
    int fin = ftp_read_reply(impl, reply, sizeof(reply), cancel_fn, cancel_ctx);
    if (rc != ALICE_SYNC_OK) {
        free(*out_data);
        *out_data = NULL;
        *out_len = 0;
        return rc;
    }
    if (fin != 226 && fin != 250) {
        free(*out_data);
        *out_data = NULL;
        *out_len = 0;
        alice_sync_set_err(err, err_cap, "FTP download failed (%d): %s", fin, reply);
        return ALICE_SYNC_ERR_IO;
    }
    return ALICE_SYNC_OK;
}

static AliceSyncResult ftp_write_raw(AliceSyncSession *sess,
                                     const char *rel_path,
                                     const unsigned char *data_bytes,
                                     size_t len,
                                     AliceSyncCancelFn cancel_fn,
                                     void *cancel_ctx,
                                     char *err,
                                     size_t err_cap)
{
    FtpImpl *impl = (FtpImpl *)sess->impl;
    char path[ALICE_SYNC_REL_SIZE + ALICE_SYNC_PATH_SIZE];
    if (!ftp_build_path(impl, rel_path, path, sizeof(path))) {
        alice_sync_set_err(err, err_cap, "FTP path too long");
        return ALICE_SYNC_ERR_INVALID;
    }

    FtpStream data;
    if (!ftp_open_data(sess, &data, cancel_fn, cancel_ctx, err, err_cap))
        return alice_sync_is_cancelled(cancel_fn, cancel_ctx) ? ALICE_SYNC_ERR_CANCELLED : ALICE_SYNC_ERR_IO;

    char cmd[1024], reply[512];
    snprintf(cmd, sizeof(cmd), "STOR %s", path);
    int code = ftp_cmd(impl, cmd, reply, sizeof(reply), cancel_fn, cancel_ctx);
    if (code != 125 && code != 150) {
        ftp_stream_close(&data);
        alice_sync_set_err(err, err_cap, "FTP STOR failed (%d): %s", code, reply);
        return code == 550 || code == 553 ? ALICE_SYNC_ERR_AUTH : ALICE_SYNC_ERR_IO;
    }
    if (!ftp_upgrade_data_tls(impl, &data, err, err_cap)) {
        ftp_stream_close(&data);
        (void)ftp_read_reply(impl, reply, sizeof(reply), NULL, NULL);
        return ALICE_SYNC_ERR_IO;
    }

    bool wrote = (len == 0) || ftp_stream_write_all(&data, data_bytes, len, cancel_fn, cancel_ctx);
    ftp_stream_close(&data);
    int fin = ftp_read_reply(impl, reply, sizeof(reply), cancel_fn, cancel_ctx);
    if (!wrote) {
        if (alice_sync_is_cancelled(cancel_fn, cancel_ctx)) {
            alice_sync_set_err(err, err_cap, "Sync cancelled");
            return ALICE_SYNC_ERR_CANCELLED;
        }
        alice_sync_set_err(err, err_cap, "FTP upload write error");
        return ALICE_SYNC_ERR_IO;
    }
    if (fin != 226 && fin != 250) {
        alice_sync_set_err(err, err_cap, "FTP upload failed (%d): %s", fin, reply);
        return ALICE_SYNC_ERR_IO;
    }
    return ALICE_SYNC_OK;
}

static AliceSyncResult ftp_rename_file(AliceSyncSession *sess,
                                       const char *old_rel,
                                       const char *new_rel,
                                       AliceSyncCancelFn cancel_fn,
                                       void *cancel_ctx,
                                       char *err,
                                       size_t err_cap)
{
    FtpImpl *impl = (FtpImpl *)sess->impl;
    char oldp[ALICE_SYNC_REL_SIZE + ALICE_SYNC_PATH_SIZE];
    char newp[ALICE_SYNC_REL_SIZE + ALICE_SYNC_PATH_SIZE];
    if (!ftp_build_path(impl, old_rel, oldp, sizeof(oldp)) ||
        !ftp_build_path(impl, new_rel, newp, sizeof(newp))) {
        alice_sync_set_err(err, err_cap, "FTP path too long");
        return ALICE_SYNC_ERR_INVALID;
    }

    char cmd[1024], reply[512];
    for (int attempt = 0; attempt < 2; ++attempt) {
        snprintf(cmd, sizeof(cmd), "RNFR %s", oldp);
        int c1 = ftp_cmd(impl, cmd, reply, sizeof(reply), cancel_fn, cancel_ctx);
        if (c1 != 350) {
            alice_sync_set_err(err, err_cap, "FTP RNFR failed (%d): %s", c1, reply);
            return ALICE_SYNC_ERR_IO;
        }
        snprintf(cmd, sizeof(cmd), "RNTO %s", newp);
        int c2 = ftp_cmd(impl, cmd, reply, sizeof(reply), cancel_fn, cancel_ctx);
        if (c2 == 250)
            return ALICE_SYNC_OK;
        if (attempt == 0) {
            snprintf(cmd, sizeof(cmd), "DELE %s", newp);
            (void)ftp_cmd(impl, cmd, reply, sizeof(reply), cancel_fn, cancel_ctx);
        } else {
            alice_sync_set_err(err, err_cap, "FTP RNTO failed (%d): %s", c2, reply);
        }
    }
    return ALICE_SYNC_ERR_IO;
}

static AliceSyncResult ftp_delete_file(AliceSyncSession *sess,
                                       const char *rel_path,
                                       AliceSyncCancelFn cancel_fn,
                                       void *cancel_ctx,
                                       char *err,
                                       size_t err_cap)
{
    FtpImpl *impl = (FtpImpl *)sess->impl;
    char path[ALICE_SYNC_REL_SIZE + ALICE_SYNC_PATH_SIZE];
    if (!ftp_build_path(impl, rel_path, path, sizeof(path))) {
        alice_sync_set_err(err, err_cap, "FTP path too long");
        return ALICE_SYNC_ERR_INVALID;
    }
    char cmd[1024], reply[512];
    snprintf(cmd, sizeof(cmd), "DELE %s", path);
    int code = ftp_cmd(impl, cmd, reply, sizeof(reply), cancel_fn, cancel_ctx);
    if (code == 250 || code == 550)
        return ALICE_SYNC_OK;
    alice_sync_set_err(err, err_cap, "FTP DELE failed (%d): %s", code, reply);
    return ALICE_SYNC_ERR_IO;
}

static const AliceSyncVtable FTP_VT = {
    .close = ftp_close,
    .list_dir = ftp_list_dir,
    .stat_file = ftp_stat_file,
    .mkdir_one = ftp_mkdir_one,
    .download = ftp_download,
    .write_raw = ftp_write_raw,
    .rename_file = ftp_rename_file,
    .delete_file = ftp_delete_file,
};

AliceSyncResult alice_sync_ftp_open(AliceSyncSession *sess,
                                    AliceSyncCancelFn cancel_fn,
                                    void *cancel_ctx,
                                    char *err,
                                    size_t err_cap)
{
    if (alice_sync_has_crlf(sess->endpoint.username) || alice_sync_has_crlf(sess->endpoint.password)) {
        alice_sync_set_err(err, err_cap, "FTP credentials contain invalid characters");
        return ALICE_SYNC_ERR_INVALID;
    }

    FtpImpl *impl = calloc(1, sizeof(*impl));
    if (!impl) {
        alice_sync_set_err(err, err_cap, "Out of memory");
        return ALICE_SYNC_ERR_IO;
    }
    impl->ctrl.fd = ALICE_INVALID_SOCKET;
    impl->tls_insecure = sess->endpoint.tls_insecure;
    impl->has_mlsd = true;
    impl->has_mlst = true;
    snprintf(impl->host, sizeof(impl->host), "%s", sess->parsed.host);
    if (sess->parsed.root_path[0])
        snprintf(impl->base_dir, sizeof(impl->base_dir), "%s", sess->parsed.root_path);
    else
        snprintf(impl->base_dir, sizeof(impl->base_dir), "/");

    if (!alice_sync_strcasecmp(sess->parsed.scheme, "ftps"))
        impl->tls_mode = FTP_TLS_IMPLICIT;
    else if (!alice_sync_strcasecmp(sess->parsed.scheme, "ftpes"))
        impl->tls_mode = FTP_TLS_EXPLICIT;
    else
        impl->tls_mode = FTP_TLS_NONE;

    if (!ftp_tls_ctx_init(impl, err, err_cap)) {
        free(impl);
        return ALICE_SYNC_ERR_IO;
    }

    impl->ctrl.fd = alice_sync_tcp_connect(sess->parsed.host, sess->parsed.port, sess->timeout_ms,
                                           cancel_fn, cancel_ctx,
                                           impl->peer_ip, sizeof(impl->peer_ip), err, err_cap);
    if (impl->ctrl.fd == ALICE_INVALID_SOCKET) {
        ftp_tls_ctx_free(impl);
        free(impl);
        return alice_sync_is_cancelled(cancel_fn, cancel_ctx) ? ALICE_SYNC_ERR_CANCELLED : ALICE_SYNC_ERR_IO;
    }

    char reply[512];
    if (impl->tls_mode == FTP_TLS_IMPLICIT) {
        if (!ftp_stream_upgrade_tls(impl, &impl->ctrl, false, err, err_cap))
            goto fail;
    }

    int banner = ftp_read_reply(impl, reply, sizeof(reply), cancel_fn, cancel_ctx);
    if (banner != 220) {
        alice_sync_set_err(err, err_cap, "Unexpected FTP greeting (%d): %s", banner, reply);
        goto fail;
    }

    if (impl->tls_mode == FTP_TLS_EXPLICIT) {
        int auth = ftp_cmd(impl, "AUTH TLS", reply, sizeof(reply), cancel_fn, cancel_ctx);
        if (auth != 234) {
            alice_sync_set_err(err, err_cap, "Server rejected Explicit FTPS (AUTH TLS: %d)", auth);
            goto fail;
        }
        if (!ftp_stream_upgrade_tls(impl, &impl->ctrl, false, err, err_cap))
            goto fail;
    }

    const char *user = sess->endpoint.username[0] ? sess->endpoint.username : "anonymous";
    const char *pass = sess->endpoint.username[0] ? sess->endpoint.password : "alicehub@local";
    char cmd[512];
    snprintf(cmd, sizeof(cmd), "USER %s", user);
    int ucode = ftp_cmd(impl, cmd, reply, sizeof(reply), cancel_fn, cancel_ctx);
    if (ucode == 331) {
        snprintf(cmd, sizeof(cmd), "PASS %s", pass);
        int pcode = ftp_cmd(impl, cmd, reply, sizeof(reply), cancel_fn, cancel_ctx);
        if (pcode != 230 && pcode != 202) {
            alice_sync_set_err(err, err_cap, "FTP authentication failed (%d): %s", pcode, reply);
            goto fail_auth;
        }
    } else if (ucode != 230 && ucode != 202) {
        alice_sync_set_err(err, err_cap, "FTP login failed (%d): %s", ucode, reply);
        goto fail_auth;
    }

    if (impl->tls_mode != FTP_TLS_NONE) {
        int pbsz = ftp_cmd(impl, "PBSZ 0", reply, sizeof(reply), cancel_fn, cancel_ctx);
        if (pbsz != 200) {
            alice_sync_set_err(err, err_cap, "FTPS PBSZ 0 failed (%d): %s", pbsz, reply);
            goto fail;
        }
        int prot = ftp_cmd(impl, "PROT P", reply, sizeof(reply), cancel_fn, cancel_ctx);
        if (prot != 200) {
            alice_sync_set_err(err, err_cap, "FTPS PROT P failed (%d): %s", prot, reply);
            goto fail;
        }
    }

    (void)ftp_cmd(impl, "OPTS UTF8 ON", reply, sizeof(reply), cancel_fn, cancel_ctx);
    int tcode = ftp_cmd(impl, "TYPE I", reply, sizeof(reply), cancel_fn, cancel_ctx);
    if (tcode != 200) {
        alice_sync_set_err(err, err_cap, "FTP TYPE I (binary mode) failed (%d): %s", tcode, reply);
        goto fail;
    }

    sess->impl = impl;
    sess->vt = &FTP_VT;
    return ALICE_SYNC_OK;

fail_auth:
    ftp_stream_close(&impl->ctrl);
    ftp_tls_ctx_free(impl);
    free(impl);
    return ALICE_SYNC_ERR_AUTH;
fail:
    ftp_stream_close(&impl->ctrl);
    ftp_tls_ctx_free(impl);
    free(impl);
    return ALICE_SYNC_ERR_IO;
}

#endif /* ALICEHUB_SYNC_HAS_FTP */
