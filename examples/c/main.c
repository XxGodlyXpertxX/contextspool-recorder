#include "contextspool.h"
#include <stdio.h>
#include <stdlib.h>
#include <string.h>

static cs_slice slice(const char *s) {
    cs_slice v = {(const uint8_t *)s, strlen(s)};
    return v;
}
int main(int argc, char **argv) {
    cs_options o;
    cs_recorder *r = NULL;
    cs_snapshot_handle *s = NULL;
    size_t n = 0;
    uint8_t *buf = NULL;
    int rc = 1, status;
    if (argc != 2) { fprintf(stderr, "Pass an absolute UTF-8 directory path\n"); return 2; }
    if (cs_abi_version() != CS_ABI_VERSION || cs_options_init(CS_ABI_VERSION, &o, sizeof(o))) return 3;
    o.directory = slice(argv[1]); o.app_id = slice("example"); o.app_version = slice("1.0");
    if ((status = cs_open(&o, &r)) != CS_OK) { fprintf(stderr, "open: %d\n", status); goto done; }
    if (cs_emit(r, CS_BREADCRUMB, CS_INFO, 1001, 42) || cs_snapshot(r, 5000, &s)) goto done;
    if (cs_snapshot_read(s, CS_TIMELINE, NULL, 0, &n)) goto done;
    buf = (uint8_t *)malloc(n ? n : 1);
    if (!buf || cs_snapshot_read(s, CS_TIMELINE, buf, n, &n)) goto done;
    fwrite(buf, 1, n, stdout);
    if (cs_shutdown(r, 5000)) goto done;
    rc = 0;
done:
    free(buf);
    if (s) cs_snapshot_free(s);
    if (r) cs_close(r);
    return rc;
}
