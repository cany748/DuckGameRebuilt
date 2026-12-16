#include <errno.h>
#include <stdlib.h>
#include <string.h>
#include <sys/iosupport.h>
#include <sys/stat.h>
#include <unistd.h>

// Two devkitPro newlib/libnx quirks that break .NET 9 System.IO on real hardware:
// 1. Under hbmenu/hbloader, libnx initializes cwd with the "sdmc:" prefix (e.g. "sdmc:/switch/DuckGame/game"),
//    and chdir("/...") preserves that prefix. .NET's Unix Path treats anything not starting with '/' as relative,
//    doubling paths in Path.GetFullPath() and making DuckFile.CreatePath() turn "sdmc:/..." into "/sdmc:".
//    sdmc is already the default devoptab, so stripping "sdmc:" when followed by '/' gives a proper POSIX path.
// 2. devkitPro newlib's mkdir() does not check FindDevice(path) == -1 before indexing devoptab_list[dev],
//    causing a NULL dereference at offset 0x68 on any path with an unknown device prefix.
// Linked with -Wl,--wrap=getcwd -Wl,--wrap=mkdir.

char *__real_getcwd(char *buf, size_t size);
int __real_mkdir(const char *path, mode_t mode);

char *__wrap_getcwd(char *buf, size_t size)
{
    char tmp[1024];
    char *res = __real_getcwd(tmp, sizeof(tmp));
    if (!res)
        return NULL;

    const char *src = (strncmp(res, "sdmc:/", 6) == 0) ? (res + 5) : res;
    size_t len = strlen(src) + 1;

    if (!buf)
    {
        size_t alloc_size = size > len ? size : len;
        char *out = (char *)malloc(alloc_size);
        if (!out)
        {
            errno = ENOMEM;
            return NULL;
        }
        memcpy(out, src, len);
        return out;
    }

    if (size == 0)
    {
        errno = EINVAL;
        return NULL;
    }
    if (len > size)
    {
        errno = ERANGE;
        return NULL;
    }
    memcpy(buf, src, len);
    return buf;
}

int __wrap_mkdir(const char *path, mode_t mode)
{
    if (!path || FindDevice(path) < 0)
    {
        errno = ENOENT;
        return -1;
    }
    return __real_mkdir(path, mode);
}
