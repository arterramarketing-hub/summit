// The phone's thermal state, for Heat.cs (Summit.Thermal.State): 0 nominal, 1 fair, 2 serious, 3 critical
// (NSProcessInfoThermalState). Unity has no API for it; the game polls this every few seconds.
#import <Foundation/Foundation.h>

extern "C" int SummitThermalState(void)
{
    return (int)[[NSProcessInfo processInfo] thermalState];
}
