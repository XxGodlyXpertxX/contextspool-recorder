#ifndef CONTEXTSPOOL_H
#define CONTEXTSPOOL_H
#include <stddef.h>
#include <stdint.h>
#ifdef __cplusplus
extern "C" {
#endif
#define CS_ABI_VERSION 1u
typedef struct cs_recorder cs_recorder;
typedef struct cs_snapshot_handle cs_snapshot_handle;
typedef struct cs_approved cs_approved;
typedef struct cs_bundle cs_bundle;
typedef struct { const uint8_t *data; size_t len; } cs_slice;
typedef struct {
    uint32_t size, abi_version;
    cs_slice directory, app_id, app_version;
    uint32_t queue_capacity, segments;
    uint64_t segment_bytes;
    uint32_t flush_ms, backpressure, durability;
} cs_options;
typedef struct {
    uint64_t accepted, dropped, rejected, persisted, overwritten, recovered, corrupt, synced;
} cs_stats_t;
enum cs_status {
    CS_OK=0, CS_INVALID_CONFIG=1, CS_INVALID_EVENT=2, CS_DROPPED=3,
    CS_QUEUE_FULL=4, CS_CLOSED=5, CS_WORKER_FAILED=6, CS_TIMEOUT=7,
    CS_BUSY=8, CS_INVALID_DATA=9, CS_APPROVAL_MISMATCH=10,
    CS_BUFFER_TOO_SMALL=11, CS_IO_ERROR=12
};
enum cs_kind { CS_EVENT=1, CS_BREADCRUMB=2 };
enum cs_level { CS_TRACE=0, CS_INFO=1, CS_WARN=2, CS_ERROR=3, CS_FATAL=4 };
enum cs_field { CS_MANIFEST=1, CS_TIMELINE=2, CS_DIGEST=3, CS_EVENTS=4, CS_STATISTICS=5 };
/* UTF-8 slices are borrowed for the duration of the call, without a trailing NUL.
   Initialize options with cs_options_init. Set backpressure 0=drop newest, 1=reject,
   2=reserve capacity for warning and higher severity events,
   durability 0=on demand, 1=interval. Directory must be absolute. */
uint32_t cs_abi_version(void);
int32_t cs_options_init(uint32_t abi, cs_options *out, size_t size);
int32_t cs_open(const cs_options *options, cs_recorder **out);
int32_t cs_emit(const cs_recorder *, uint32_t kind, uint32_t level, uint32_t code, int64_t value);
int32_t cs_flush(const cs_recorder *, uint32_t timeout_ms);
int32_t cs_stats(const cs_recorder *, cs_stats_t *out);
int32_t cs_shutdown(const cs_recorder *, uint32_t timeout_ms);
/* Close frees the handle. Call shutdown first to observe flush errors.
   Operations on a live handle are thread-safe. Free/close must not race any call. */
int32_t cs_close(cs_recorder *);
int32_t cs_snapshot(const cs_recorder *, uint32_t timeout_ms, cs_snapshot_handle **out);
/* Query size with buffer=NULL, capacity=0. Bytes are not NUL terminated.
   Snapshot and approved handles remain valid after recorder close. */
int32_t cs_snapshot_read(const cs_snapshot_handle *, uint32_t field, uint8_t *buffer,
                         size_t capacity, size_t *required);
int32_t cs_snapshot_approve(const cs_snapshot_handle *, cs_slice digest, cs_approved **out);
int32_t cs_snapshot_export(const cs_approved *, cs_slice absolute_zip_path);
int32_t cs_snapshot_free(cs_snapshot_handle *);
int32_t cs_approved_free(cs_approved *);
/* Read-only inspection of a local v1 archive. No extraction or approval capability.
   Hashes verify consistency with the untrusted manifest, not authenticity. */
int32_t cs_bundle_open(cs_slice absolute_zip_path, cs_bundle **out);
/* Validates all fields, then releases the timeline. Field 2 is unavailable.
   Consumers must reconstruct and verify its manifest digest before use. */
int32_t cs_bundle_open_compact(cs_slice absolute_zip_path, cs_bundle **out);
int32_t cs_bundle_read(const cs_bundle *, uint32_t field, uint8_t *buffer,
                       size_t capacity, size_t *required);
int32_t cs_bundle_free(cs_bundle *);
/* Copy up to capacity bytes starting at offset. Output is not NUL terminated.
   written must be valid; buffer must be writable and must not overlap the bundle.
   The offset may equal the field length. Free must not race this call. */
int32_t cs_bundle_read_range(const cs_bundle *, uint32_t field, size_t offset,
                             uint8_t *buffer, size_t capacity, size_t *written);
/* Read at most 65536 bytes from a local, no-follow dictionary. Supply a
   writable buffer of at least 65536 bytes and a valid length pointer.
   The path is absolute UTF-8. Output bytes are not NUL terminated. */
int32_t cs_dictionary_read(cs_slice absolute_path, uint8_t *buffer,
                           size_t capacity, size_t *required);
#ifdef __cplusplus
}
#endif
#endif
