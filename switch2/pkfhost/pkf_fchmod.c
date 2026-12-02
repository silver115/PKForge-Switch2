// libnx's SD card driver (fs_dev.c) answers fchmod with ENOSYS: FAT and exFAT keep no file modes. .NET's File.Copy
// sets the copy's mode last and fails on any error but EPERM, the answer of file systems that keep no modes, so every
// File.Copy failed on the console with "Function not implemented" (the Bank's index backup, so the Autopilot's Apply).
// The Makefile links with --wrap=fchmod, so System.Native's calls come here.
#include <errno.h>
#include <sys/types.h>

int __real_fchmod(int fd, mode_t mode);

int __wrap_fchmod(int fd, mode_t mode) {
    int result = __real_fchmod(fd, mode);
    if (result != 0 && errno == ENOSYS)
        errno = EPERM;
    return result;
}
