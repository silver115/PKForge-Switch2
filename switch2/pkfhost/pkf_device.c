// Keeping the screen on (the Poképark's screensaver) and rumbling the controller (PKForge's haptic taps).
#include "pkf_host.h"

void pkf_keep_awake(s32 on) {
    // As video players do (KaiPlayer, KaiTube): the console does not dim or sleep while media plays.
    appletSetMediaPlaybackState(on != 0);
}

// Handheld, then player 1 as Joy-Con pair and as Pro Controller, as KaiTube's borealis input sets them up.
static HidVibrationDeviceHandle g_rumble[3][2];
static bool g_rumble_ready[3], g_rumble_tried;

s64 pkf_rumble(float amplitude, float frequency) {
    if (!g_rumble_tried) {
        g_rumble_tried = true;
        g_rumble_ready[0] = R_SUCCEEDED(hidInitializeVibrationDevices(g_rumble[0], 2, HidNpadIdType_Handheld, HidNpadStyleTag_NpadHandheld));
        g_rumble_ready[1] = R_SUCCEEDED(hidInitializeVibrationDevices(g_rumble[1], 2, HidNpadIdType_No1, HidNpadStyleTag_NpadJoyDual));
        g_rumble_ready[2] = R_SUCCEEDED(hidInitializeVibrationDevices(g_rumble[2], 2, HidNpadIdType_No1, HidNpadStyleTag_NpadFullKey));
    }
    HidVibrationValue values[2];
    for (int i = 0; i < 2; i++) {
        values[i].amp_low = amplitude;
        values[i].freq_low = frequency;
        values[i].amp_high = amplitude;
        values[i].freq_high = frequency * 2;
    }
    bool sent = false;
    for (int group = 0; group < 3; group++)
        if (g_rumble_ready[group] && R_SUCCEEDED(hidSendVibrationValues(g_rumble[group], values, 2))) sent = true;
    return sent ? 0 : PKF_IO_FAILED;
}
