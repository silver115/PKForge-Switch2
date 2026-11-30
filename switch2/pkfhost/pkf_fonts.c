// The console's shared fonts (pl service): Nintendo's own faces for Latin, Chinese, Korean and symbols, already in
// memory, so PKForge can use them as fallbacks without carrying them in the .nro.
#include "pkf_host.h"

static bool g_pl;

s64 pkf_shared_font(s32 type, const void** data, u64* size) {
    if (!g_pl) {
        Result rc = plInitialize(PlServiceType_User);
        if (R_FAILED(rc)) return -(s64)rc;
        g_pl = true;
    }
    PlFontData font;
    Result rc = plGetSharedFontByType(&font, (PlSharedFontType)type);
    if (R_FAILED(rc)) return -(s64)rc;
    *data = font.address;
    *size = font.size;
    return 0;
}
