// Adapt libfuse's platform-specific structs to the snapshot index in .NET.
#define _GNU_SOURCE
#define FUSE_USE_VERSION 31
#include <fuse3/fuse.h>
#include <errno.h>
#include <fcntl.h>
#include <limits.h>
#include <stdint.h>
#include <stdlib.h>
#include <unistd.h>

// lookup returns -1 in size for a directory. Only open requests object names.
typedef int (*lookup_fn)(const char *, int64_t *size, int64_t *ticks, char *image, char *hash);
typedef int (*emit_fn)(void *, const char *, int64_t);
typedef int (*list_fn)(const char *, int64_t, void *, emit_fn);

struct snapshot {
    lookup_fn lookup;
    list_fn list;
    int objects;
    gid_t group;
    int64_t bytes, count;
};

static struct snapshot *tree(void)
{
    return fuse_get_context()->private_data;
}

static int attributes(const char *path, struct stat *st, struct fuse_file_info *fi)
{
    (void)fi;
    int64_t size, ticks;
    int rc = tree()->lookup(path, &size, &ticks, NULL, NULL);
    if (rc) return rc;

    struct timespec modified = {
        .tv_sec = ticks / 10000000 - 62135596800LL,
        .tv_nsec = (ticks % 10000000) * 100
    };
    *st = (struct stat) {
        .st_mode = size < 0 ? S_IFDIR | 0550 : S_IFREG | 0440,
        .st_uid = geteuid(),
        .st_gid = tree()->group,
        .st_nlink = size < 0 ? 2 : 1,
        .st_size = size < 0 ? 0 : size,
        .st_blocks = size < 0 ? 0 : size / 512 + (size % 512 != 0),
        .st_blksize = 4096,
        .st_atim = modified, .st_mtim = modified, .st_ctim = modified
    };
    return 0;
}

struct listing { void *buf; fuse_fill_dir_t fill; };

static int emit(void *context, const char *name, int64_t next)
{
    struct listing *page = context;
    return page->fill(page->buf, name, NULL, next, 0);
}

static int list_dir(const char *path, void *buf, fuse_fill_dir_t fill, off_t offset,
                    struct fuse_file_info *fi, enum fuse_readdir_flags flags)
{
    (void)fi;
    (void)flags;
    if (offset < 0) return -EINVAL;
    struct listing page = { buf, fill };
    return tree()->list(path, offset, &page, emit);
}

struct handle { int fd; int64_t size; };

static int open_file(const char *path, struct fuse_file_info *fi)
{
    if ((fi->flags & O_ACCMODE) != O_RDONLY || (fi->flags & (O_TRUNC | O_CREAT)))
        return -EROFS;

    char image[33] = {0}, hash[65] = {0};
    int64_t size, ticks;
    int rc = tree()->lookup(path, &size, &ticks, image, hash);
    if (rc) return rc;
    if (size < 0) return -EISDIR;

    // Only the two validated object identifiers reach openat. Pin the file
    // descriptor for this handle so a disconnect can't redirect an open read.
    int dir = openat(tree()->objects, image, O_RDONLY | O_DIRECTORY | O_NOFOLLOW | O_CLOEXEC);
    if (dir < 0) return -EIO;
    int fd = openat(dir, hash, O_RDONLY | O_NOFOLLOW | O_NONBLOCK | O_CLOEXEC);
    close(dir);
    if (fd < 0) return -EIO;
    struct stat st;
    if (fstat(fd, &st) || !S_ISREG(st.st_mode) || st.st_size != size) {
        close(fd);
        return -EIO;
    }
    struct handle *file = malloc(sizeof(*file));
    if (!file) {
        close(fd);
        return -ENOMEM;
    }
    *file = (struct handle) { fd, size };
    fi->fh = (uintptr_t)file;
    return 0;
}

static int read_file(const char *path, char *buf, size_t count, off_t offset,
                     struct fuse_file_info *fi)
{
    (void)path;
    struct handle *file = (void *)(uintptr_t)fi->fh;
    if (offset < 0 || count > INT_MAX) return -EINVAL;
    if (offset >= file->size) return 0;
    if (count > (size_t)(file->size - offset)) count = file->size - offset;
    size_t done = 0;
    while (done < count) {
        ssize_t n = pread(file->fd, buf + done, count - done, offset + done);
        if (n < 0 && errno == EINTR) continue;
        // An early EOF would otherwise silently zero-fill the rest in FUSE.
        if (n <= 0) return -EIO;
        done += n;
    }
    return (int)done;
}

static int release_file(const char *path, struct fuse_file_info *fi)
{
    (void)path;
    struct handle *file = (void *)(uintptr_t)fi->fh;
    close(file->fd);
    free(file);
    return 0;
}

static int volume(const char *path, struct statvfs *st)
{
    (void)path;
    int64_t bytes = tree()->bytes;
    *st = (struct statvfs) {
        .f_bsize = 4096, .f_frsize = 4096, .f_blocks = bytes / 4096 + (bytes % 4096 != 0),
        .f_files = tree()->count, .f_namemax = 255, .f_flag = ST_RDONLY
    };
    return 0;
}

int rv_mount(const char *objects, char *target, int64_t group, int64_t bytes, int64_t count,
             lookup_fn lookup, list_fn list)
{
    const struct fuse_operations ops = {
        .getattr = attributes, .readdir = list_dir, .open = open_file,
        .read = read_file, .release = release_file, .statfs = volume
    };
    struct snapshot snapshot = {
        .lookup = lookup, .list = list, .group = group < 0 ? getegid() : (gid_t)group,
        .bytes = bytes, .count = count,
        .objects = open(objects, O_RDONLY | O_DIRECTORY | O_NOFOLLOW | O_CLOEXEC)
    };
    if (snapshot.objects < 0) return -errno;

    char *args[] = {
        "rv-nkds", "-f", "-o",
        group < 0 ? "ro,nodev,nosuid,noexec,default_permissions"
                  : "ro,nodev,nosuid,noexec,default_permissions,allow_other",
        target, NULL
    };
    int result = fuse_main(5, args, &ops, &snapshot);
    close(snapshot.objects);
    return result;
}
