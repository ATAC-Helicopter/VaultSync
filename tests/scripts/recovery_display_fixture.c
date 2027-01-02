#define main recovery_display_main
#include "../../src/VaultSync.RecoveryHost/Native/display-launch.c"
#undef main

#include <assert.h>

int main(void)
{
    /* The parent is PID 1 in a mount namespace with a synthetic /dev. Device
       nodes are inspected with stat only. The fixture never opens a DRM device. */
    assert(getppid() == 1);
    assert(!has_display_device());
    assert(mkdir("/dev/dri", 0700) == 0);
    int regular = open("/dev/dri/card2", O_CREAT | O_EXCL | O_WRONLY, 0600);
    assert(regular >= 0 && close(regular) == 0);
    assert(symlink("card2", "/dev/dri/card3") == 0);
    assert(mknod("/dev/dri/card4", S_IFCHR | 0600, makedev(1, 3)) == 0);
    assert(mknod("/dev/dri/card5", S_IFCHR | 0600, makedev(DRM_DEVICE_MAJOR, 128)) == 0);
    assert(!has_display_device());
    assert(wait_for_display_device() == 74);

    pid_t child = fork();
    assert(child >= 0);
    if (child == 0) {
        const struct timespec pause = { .tv_sec = 0, .tv_nsec = 250000000 };
        (void)nanosleep(&pause, NULL);
        _exit(mknod("/dev/dri/card7", S_IFCHR | 0600, makedev(DRM_DEVICE_MAJOR, 7)) == 0 ? 0 : 1);
    }
    char *argv[] = { "recovery-display-launch", "--wait-for-display-device", NULL };
    assert(recovery_display_main(2, argv) == 0);
    int status = 0;
    assert(waitpid(child, &status, 0) == child && WIFEXITED(status) && WEXITSTATUS(status) == 0);
    assert(has_display_device());
    return 0;
}
