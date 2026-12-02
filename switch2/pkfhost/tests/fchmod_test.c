// pkf_fchmod.c, on the build host: gcc -std=c11 -Wall -Werror tests/fchmod_test.c pkf_fchmod.c
#include <assert.h>
#include <errno.h>
#include <sys/types.h>

int __wrap_fchmod(int fd, mode_t mode);

static int answer, answer_errno;

// Stands in for newlib's fchmod, which the console build reaches through --wrap.
int __real_fchmod(int fd, mode_t mode) {
    errno = answer_errno;
    return answer;
}

int main(void) {
    // libnx's "not implemented" becomes the "this file system keeps no modes" answer File.Copy accepts.
    answer = -1, answer_errno = ENOSYS;
    assert(__wrap_fchmod(3, 0644) == -1 && errno == EPERM);
    // Other errors and success pass through.
    answer = -1, answer_errno = EBADF;
    assert(__wrap_fchmod(3, 0644) == -1 && errno == EBADF);
    answer = 0, answer_errno = 0;
    assert(__wrap_fchmod(3, 0644) == 0);
    return 0;
}
