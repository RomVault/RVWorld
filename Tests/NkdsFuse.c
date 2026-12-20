// Exercise the production callbacks with libfuse's option parser without /dev/fuse.
#define _GNU_SOURCE
#define FUSE_USE_VERSION 31
#include <fuse3/fuse.h>
#include <fuse3/fuse_lowlevel.h>
#include <assert.h>
#include <stdio.h>
#include <string.h>

static int exercise(int argc, char **argv, const struct fuse_operations *ops, void *data);
// Only libfuse's request loop normally installs this thread-local context.
static struct fuse_context context;
#define fuse_get_context() (&context)
#undef fuse_main
#define fuse_main exercise
#include "../RomVaultCmd/Nkds/rvfuse.c"

struct cursor { int count; const char *name; off_t next; };

static int one_name(void *buf, const char *name, const struct stat *st, off_t next,
                    enum fuse_fill_dir_flags flags)
{
    (void)st;
    (void)flags;
    struct cursor *page = buf;
    if (page->count) return 1;
    assert(strcmp(page->name, name) == 0);
    page->count++;
    page->next = next;
    return 0;
}

static int exercise(int argc, char **argv, const struct fuse_operations *ops, void *data)
{
    int grouped = getenv("TEST_GROUP") != NULL;
    assert(argc == 5 && strstr(argv[3], "ro,") && strstr(argv[3], "default_permissions"));
    assert((strstr(argv[3], "allow_other") != NULL) == grouped);
    struct fuse_args args = FUSE_ARGS_INIT(argc, argv);
    struct fuse_cmdline_opts options = {0};
    assert(fuse_parse_cmdline(&args, &options) == 0 && options.foreground);
    struct fuse *fuse = fuse_new(&args, ops, sizeof(*ops), data);
    assert(fuse);
    context.private_data = data;

    struct stat st;
    assert(ops->getattr("/", &st, NULL) == 0 && S_ISDIR(st.st_mode));
    assert(ops->getattr("/Set A/Empty", &st, NULL) == 0 && S_ISDIR(st.st_mode));
    assert(ops->getattr("/Directories", &st, NULL) == -ENOENT);
    assert(ops->getattr("/../store", &st, NULL) == -ENOENT);

    const char *path = "/Set B/温泉.bin";
    assert(ops->getattr(path, &st, NULL) == 0);
    assert(st.st_mode == (S_IFREG | 0440) && st.st_size == 13);
    assert(st.st_gid == (grouped ? 4567 : getegid()));
    assert(st.st_mtim.tv_sec == 1700000000 && st.st_mtim.tv_nsec == 123456700);
    assert(ops->getattr("/Set A/file.bin", &st, NULL) == 0 && st.st_mtim.tv_sec == 1600000000);
    assert(ops->getattr("/zero", &st, NULL) == 0 && st.st_size == 0);
    struct statvfs stats;
    assert(ops->statfs("/", &stats) == 0 && stats.f_flag == ST_RDONLY && stats.f_files == 7);

    struct fuse_file_info fi = {0};
    const char *names[] = { ".", "..", "温泉.bin" };
    off_t offset = 0;
    for (int i = 0; i < 3; i++) {
        struct cursor page = { .name = names[i] };
        assert(ops->readdir("/Set B", &page, one_name, offset, &fi, 0) == 0);
        assert(page.count == 1 && page.next == i + 1);
        offset = page.next;
    }

    fi.flags = O_WRONLY;
    assert(ops->open(path, &fi) == -EROFS);
    fi.flags = O_RDONLY;
    assert(ops->open(path, &fi) == 0);
    char bytes[16];
    assert(ops->read(path, bytes, 10, 9, &fi) == 4 && !memcmp(bytes, "data", 4));
    assert(ops->read(path, bytes, 8, 0, &fi) == 8 && !memcmp(bytes, "original", 8));
    assert(ops->read(path, bytes, 3, 13, &fi) == 0);
    assert(ops->release(path, &fi) == 0);
    assert(ops->open("/zero", &fi) == 0);
    assert(ops->read("/zero", bytes, 3, 0, &fi) == 0);
    assert(ops->release("/zero", &fi) == 0);

    // The test mount is a private copy. Simulate a backing file cut short
    // after opening and check both the existing handle and a subsequent open.
    assert(ops->open(path, &fi) == 0);
    char image[33] = {0}, hash[65] = {0};
    int64_t size, ticks;
    assert(tree()->lookup(path, &size, &ticks, image, hash) == 0);
    int dir = openat(tree()->objects, image, O_RDONLY | O_DIRECTORY);
    assert(dir >= 0);
    int fd = openat(dir, hash, O_WRONLY | O_NOFOLLOW);
    assert(fd >= 0 && ftruncate(fd, 4) == 0);
    close(fd);
    close(dir);
    assert(ops->read(path, bytes, 13, 0, &fi) == -EIO);
    assert(ops->release(path, &fi) == 0);
    assert(ops->open(path, &fi) == -EIO);

    fuse_destroy(fuse);
    fuse_opt_free_args(&args);
    free(options.mountpoint);
    puts("Snapshot FUSE callbacks passed.");
    return 0;
}
