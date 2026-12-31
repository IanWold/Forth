#include <stdarg.h>
#include <stdbool.h>
#include <stddef.h>
#include <stdint.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#include <wchar.h>

#ifdef _WIN32
#include <windows.h>
#define EXPORT __declspec(dllexport)
#define STDCALL __stdcall
#else
#include <dlfcn.h>
#include <errno.h>
#include <pthread.h>
#include <time.h>
#include <unistd.h>
#define EXPORT __attribute__((visibility("default")))
#define STDCALL
#endif

EXPORT int8_t echo_int8(int8_t v) { return v; }
EXPORT uint8_t echo_uint8(uint8_t v) { return v; }
EXPORT int16_t echo_int16(int16_t v) { return v; }
EXPORT uint16_t echo_uint16(uint16_t v) { return v; }
EXPORT int32_t echo_int32(int32_t v) { return v; }
EXPORT uint32_t echo_uint32(uint32_t v) { return v; }
EXPORT int64_t echo_int64(int64_t v) { return v; }
EXPORT uint64_t echo_uint64(uint64_t v) { return v; }
EXPORT long echo_long(long v) { return v; }
EXPORT unsigned long echo_ulong(unsigned long v) { return v; }
EXPORT intptr_t echo_n(intptr_t v) { return v; }
EXPORT uintptr_t echo_u(uintptr_t v) { return v; }
EXPORT bool echo_bool(bool v) { return v; }
EXPORT int32_t bool_value(bool v) { return v ? 1 : 0; }
EXPORT bool make_bool(int32_t v) { return v != 0; }
EXPORT double echo_double(double v) { return v; }
EXPORT float echo_float(float v) { return v; }
EXPORT double float_to_double(float v) { return v; }
EXPORT void *echo_pointer(void *v) { return v; }
EXPORT int32_t long_bits(void) { return (int32_t)(sizeof(long) * 8); }
EXPORT int32_t pointer_bits(void) { return (int32_t)(sizeof(void *) * 8); }

EXPORT const char *echo_string(const char *s) { return s; }
EXPORT size_t string_bytes(const char *s) { return strlen(s); }
EXPORT const char *null_string(void) { return NULL; }
EXPORT int32_t is_null(const void *p) { return p == NULL; }
EXPORT const wchar_t *echo_wide(const wchar_t *s) { return s; }
EXPORT size_t wide_units(const wchar_t *s) { return wcslen(s); }
EXPORT int32_t wide_bits(void) { return (int32_t)(sizeof(wchar_t) * 8); }

EXPORT int64_t sum_bytes(const uint8_t *bytes, int64_t count) {
    int64_t sum = 0;

    for (int64_t i = 0; i < count; i++) {
        sum = sum * 3 + bytes[i];
    }

    return sum;
}

EXPORT int64_t sum_ints(int64_t a1, int64_t a2, int64_t a3, int64_t a4, int64_t a5, int64_t a6, int64_t a7, int64_t a8, int64_t a9, int64_t a10, int64_t a11, int64_t a12) {
    return a1 + 2 * a2 + 3 * a3 + 4 * a4 + 5 * a5 + 6 * a6 + 7 * a7 + 8 * a8 + 9 * a9 + 10 * a10 + 11 * a11 + 12 * a12;
}

EXPORT double mixed(int32_t i1, double d1, int8_t i2, float f2, int64_t i3, double d3, uint16_t i4, double d4, int32_t i5, float f5, int64_t i6, double d6, int8_t i7, double d7, int32_t i8, float f8, int64_t i9, double d9, int16_t i10, double d10) {
    return i1 + 2 * d1 + 3 * i2 + 4 * f2 + 5 * i3 + 6 * d3 + 7 * i4 + 8 * d4 + 9 * i5 + 10 * f5 + 11 * i6 + 12 * d6 + 13 * i7 + 14 * d7 + 15 * i8 + 16 * f8 + 17 * i9 + 18 * d9 + 19 * i10 + 20 * d10;
}

EXPORT float floats(float f1, float f2, float f3, float f4, float f5, float f6, float f7, float f8, float f9, float f10) {
    return f1 + 2 * f2 + 3 * f3 + 4 * f4 + 5 * f5 + 6 * f6 + 7 * f7 + 8 * f8 + 9 * f9 + 10 * f10;
}

EXPORT int64_t small_args(int64_t a1, int64_t a2, int64_t a3, int64_t a4, int64_t a5, int64_t a6, int64_t a7, int64_t a8, int8_t s1, int16_t s2, int32_t s3, int8_t s4, float f, uint8_t s5) {
    return a1 + a2 + a3 + a4 + a5 + a6 + a7 + a8 + 1000 * s1 + 100000 * s2 + 10 * s3 + 7 * s4 + (int64_t)(f * 4) + 3 * s5;
}

struct record {
    int8_t tiny;
    uint8_t unsigned8;
    int16_t shorty;
    int32_t number;
    int64_t big;
    float ratio;
    double precise;
    void *self;
    char name[16];
};

EXPORT size_t record_field(int32_t field) {
    switch (field) {
        case 0: return offsetof(struct record, tiny);
        case 1: return offsetof(struct record, unsigned8);
        case 2: return offsetof(struct record, shorty);
        case 3: return offsetof(struct record, number);
        case 4: return offsetof(struct record, big);
        case 5: return offsetof(struct record, ratio);
        case 6: return offsetof(struct record, precise);
        case 7: return offsetof(struct record, self);
        case 8: return offsetof(struct record, name);
        default: return sizeof(struct record);
    }
}

EXPORT void fill_record(struct record *r) {
    r->tiny = -5;
    r->unsigned8 = 200;
    r->shorty = -300;
    r->number = -70000;
    r->big = -5000000000LL;
    r->ratio = 1.5f;
    r->precise = 0.25;
    r->self = r;
    strcpy(r->name, "h\xC3\xA9llo");
}

EXPORT int32_t check_record(const struct record *r) {
    return r->tiny == -7 && r->unsigned8 == 250 && r->shorty == -1000 && r->number == -123456 && r->big == 9000000000LL && r->ratio == 0.75f && r->precise == 0.125 && r->self == r && strcmp(r->name, "ok") == 0;
}

EXPORT int64_t call_int(int64_t (*f)(int64_t), int64_t v) { return f(v); }
EXPORT int64_t call_twice(int64_t (*f)(int64_t), int64_t v) { return f(f(v)); }
EXPORT double call_double(double (*f)(double), double v) { return f(v); }
EXPORT float call_float(float (*f)(float), float v) { return f(v); }
EXPORT bool call_bool(bool (*f)(int64_t), int64_t v) { return f(v); }
EXPORT uint8_t call_uint8(uint8_t (*f)(uint8_t), uint8_t v) { return f(v); }
EXPORT int32_t call_int32(int32_t (*f)(int32_t), int32_t v) { return f(v); }
EXPORT void *call_pointer(void *(*f)(void *), void *p) { return f(p); }
EXPORT int32_t call_string(int32_t (*f)(const char *), const char *s) { return f(s); }
EXPORT void call_void(void (*f)(void)) { f(); }

static void (*kept)(void);

EXPORT void keep_callback(void (*f)(void)) { kept = f; }
EXPORT void *kept_callback(void) { return (void *)kept; }

EXPORT int32_t call_small(int32_t (*f)(int8_t, uint16_t, bool, float, int32_t)) {
    return f(-3, 65000, true, 2.5f, -7);
}

EXPORT int64_t call_many(int64_t (*f)(int64_t, int64_t, int64_t, int64_t, int64_t, int64_t, int64_t, int64_t, int64_t, int64_t, double, double, double, double, double, double, double, double, double, double)) {
    return f(1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 0.5, 1.5, 2.5, 3.5, 4.5, 5.5, 6.5, 7.5, 8.5, 9.5);
}

EXPORT double call_mixed(double (*f)(int8_t, double, int32_t, float, int64_t, double, int16_t, float, int64_t, double, int32_t, double)) {
    return f(-1, 0.5, 2, 1.25f, -3, 2.5, 4, 0.75f, 5, 3.5, -6, 4.5);
}

typedef struct counter {
    int64_t next;
} counter;

EXPORT counter *counter_new(int64_t start) {
    counter *c = malloc(sizeof(counter));
    c->next = start;
    return c;
}

EXPORT int64_t counter_next(counter *c) { return c->next++; }
EXPORT void counter_free(counter *c) { free(c); }
EXPORT counter *counter_null(void) { return NULL; }
EXPORT counter *counter_same(counter *c) { return c; }

EXPORT int32_t make_counter(counter **out, int64_t start) {
    *out = counter_new(start);
    return 1;
}

EXPORT int64_t call_handle(int64_t (*f)(counter *), counter *c) { return f(c); }

EXPORT void split_int64(int64_t v, int32_t *high, uint32_t *low) {
    *high = (int32_t)(v >> 32);
    *low = (uint32_t)v;
}

EXPORT void out_floats(double *d, float *f) {
    *d = 0.125;
    *f = 2.5f;
}

EXPORT void out_small(int8_t *tiny, bool *flag, uint16_t *unsigned16) {
    *tiny = -2;
    *flag = true;
    *unsigned16 = 65535;
}

EXPORT int32_t ctest_counter = 42;
EXPORT double ctest_ratio = 0.5;
EXPORT const char *ctest_name = "ctest \xC3\xA9";

EXPORT int32_t *out_global(void **p) {
    *p = &ctest_counter;
    return &ctest_counter;
}

EXPORT int32_t bump_counter(void) { return ++ctest_counter; }

EXPORT int32_t STDCALL std_sub(int32_t a, int32_t b) { return a - b; }

EXPORT int64_t STDCALL std_mixed(int8_t a, double b, int64_t c) { return a + (int64_t)(b * 10) + c * 100; }

EXPORT int32_t call_std(int32_t (STDCALL *f)(int32_t, int32_t), int32_t a, int32_t b) { return f(a, b); }

EXPORT int64_t sum_va(int32_t count, ...) {
    va_list list;
    int64_t sum = 0;

    va_start(list, count);

    for (int32_t i = 0; i < count; i++) {
        sum = sum * 10 + va_arg(list, int64_t);
    }

    va_end(list);
    return sum;
}

EXPORT double sum_vd(int32_t count, ...) {
    va_list list;
    double sum = 0;

    va_start(list, count);

    for (int32_t i = 0; i < count; i++) {
        sum = sum * 10 + va_arg(list, double);
    }

    va_end(list);
    return sum;
}

EXPORT double sum_vmixed(int32_t pairs, ...) {
    va_list list;
    double sum = 0;

    va_start(list, pairs);

    for (int32_t i = 0; i < pairs; i++) {
        int32_t whole = va_arg(list, int32_t);
        double part = va_arg(list, double);
        sum = sum * 10 + whole + part;
    }

    va_end(list);
    return sum;
}

EXPORT int32_t format_text(char *buffer, size_t size, const char *format, ...) {
    va_list list;

    va_start(list, format);
    int32_t written = vsnprintf(buffer, size, format, list);
    va_end(list);

    return written;
}

#ifdef _WIN32
static DWORD WINAPI on_thread(LPVOID data) {
    void (*f)(void) = (void (*)(void))data;
    f();
    return 0;
}

EXPORT void call_on_thread(void (*f)(void)) {
    HANDLE thread = CreateThread(NULL, 0, on_thread, (LPVOID)f, 0, NULL);
    WaitForSingleObject(thread, INFINITE);
    CloseHandle(thread);
}

EXPORT void sleep_ms(int32_t ms) { Sleep((DWORD)ms); }

EXPORT int32_t announce_usleep(uint32_t microseconds) {
    fputs("Napping\n", stdout);
    fflush(stdout);
    Sleep((DWORD)(microseconds / 1000));
    return 0;
}

EXPORT int32_t fail_after(int32_t ms, int32_t code) {
    Sleep((DWORD)ms);
    SetLastError((DWORD)code);
    return -1;
}
#else
static void *on_thread(void *data) {
    void (*f)(void) = (void (*)(void))data;
    f();
    return NULL;
}

EXPORT void call_on_thread(void (*f)(void)) {
    pthread_t thread;
    pthread_create(&thread, NULL, on_thread, (void *)f);
    pthread_join(thread, NULL);
}

EXPORT void sleep_ms(int32_t ms) {
    struct timespec time = { ms / 1000, (long)(ms % 1000) * 1000000L };

    while (nanosleep(&time, &time) == -1 && errno == EINTR) {
    }
}

static void *announce_nap(void *data) {
    (void)data;
    usleep(100000);
    fputs("Napping\n", stdout);
    fflush(stdout);
    return NULL;
}

EXPORT int32_t announce_usleep(uint32_t microseconds) {
    pthread_t thread;
    pthread_create(&thread, NULL, announce_nap, NULL);
    pthread_detach(thread);
    return usleep(microseconds);
}

EXPORT int32_t fail_after(int32_t ms, int32_t code) {
    sleep_ms(ms);
    errno = code;
    return -1;
}

static void (*result_int)(void *, int);
static int (*create_function)(void *, const char *, int, int, void *, void (*)(void *, int, void **), void *, void *, void *);

static void announce_query(void *context, int count, void **values) {
    (void)count;
    (void)values;
    fputs("Querying\n", stdout);
    fflush(stdout);
    result_int(context, 1);
}

static int add_announce(void *db, char **message, const void *routines) {
    (void)message;
    (void)routines;
    return create_function(db, "announce", 0, 1, NULL, announce_query, NULL, NULL, NULL);
}

EXPORT int32_t announce_queries(const char *library) {
    void *sqlite = dlopen(library, RTLD_NOW);
    int (*auto_extension)(void (*)(void)) = sqlite ? (int (*)(void (*)(void)))dlsym(sqlite, "sqlite3_auto_extension") : NULL;

    result_int = sqlite ? (void (*)(void *, int))dlsym(sqlite, "sqlite3_result_int") : NULL;
    create_function = sqlite ? (int (*)(void *, const char *, int, int, void *, void (*)(void *, int, void **), void *, void *, void *))dlsym(sqlite, "sqlite3_create_function_v2") : NULL;

    if (!auto_extension || !result_int || !create_function) {
        return -1;
    }

    return auto_extension((void (*)(void))add_announce);
}
#endif

EXPORT void announce_sleep_ms(int32_t ms) {
    fputs("Napping\n", stdout);
    fflush(stdout);
    sleep_ms(ms);
}

static int32_t gathered;
static int32_t missed;

EXPORT int32_t gather(int32_t count) {
    int32_t arrived = __atomic_add_fetch(&gathered, 1, __ATOMIC_SEQ_CST);
    int32_t all = (arrived + count - 1) / count * count;

    for (int32_t i = 0; __atomic_load_n(&gathered, __ATOMIC_SEQ_CST) < all; i++) {
        if (i == 6000 || __atomic_load_n(&missed, __ATOMIC_SEQ_CST)) {
            __atomic_store_n(&missed, 1, __ATOMIC_SEQ_CST);
            return 0;
        }

        sleep_ms(10);
    }

    return 1;
}

static int64_t uploaded;

EXPORT int64_t upload(int64_t (*read)(char *buffer, int64_t room)) {
    char buffer[16];

    for (uploaded = 0;;) {
        int64_t got = read(buffer, (int64_t)sizeof buffer);

        if (got == 0x10000000) {
            uploaded = -1;
            return -1;
        }

        if (got == 0) {
            return uploaded;
        }

        uploaded += got;
    }
}

EXPORT int64_t last_upload(void) { return uploaded; }

static int32_t stepped;

EXPORT int32_t run_steps(int32_t steps, int32_t ms, int32_t (*progress)(void)) {
    for (stepped = 0; stepped < steps; stepped++) {
        if (progress() != 0) {
            return 9;
        }

        sleep_ms(ms);
    }

    return 101;
}

EXPORT int32_t steps_done(void) { return stepped; }

typedef struct stream {
    char *data;
    size_t length;
    size_t capacity;
    size_t position;
    int32_t closed;
} stream;

EXPORT stream *stream_new(const char *text) {
    stream *s = calloc(1, sizeof(stream));
    size_t length = strlen(text);

    s->capacity = length + 16;
    s->data = malloc(s->capacity);
    s->length = length;
    memcpy(s->data, text, length + 1);

    return s;
}

EXPORT int64_t stream_read(stream *s, uint8_t *buffer, int64_t size) {
    size_t left = s->length - s->position;
    size_t count = (size_t)size < left ? (size_t)size : left;

    memcpy(buffer, s->data + s->position, count);
    s->position += count;

    return (int64_t)count;
}

EXPORT int64_t stream_write(stream *s, const uint8_t *bytes, int64_t size) {
    if (s->length + (size_t)size + 1 > s->capacity) {
        s->capacity = (s->length + (size_t)size + 1) * 2;
        s->data = realloc(s->data, s->capacity);
    }

    memcpy(s->data + s->length, bytes, (size_t)size);
    s->length += (size_t)size;
    s->data[s->length] = 0;

    return size;
}

EXPORT const char *stream_text(stream *s) { return s->data; }

EXPORT void stream_free(stream *s) {
    free(s->data);
    free(s);
}
