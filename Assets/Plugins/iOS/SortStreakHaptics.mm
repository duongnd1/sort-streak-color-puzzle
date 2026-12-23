#import <Foundation/Foundation.h>
#import <UIKit/UIKit.h>
#import <CoreHaptics/CoreHaptics.h>

static CHHapticEngine *sHapticEngine = nil;

static void EnsureHapticEngine(void) {
    if (@available(iOS 13.0, *)) {
        if (!CHHapticEngine.capabilitiesForHardware.supportsHaptics) {
            return;
        }
        if (sHapticEngine == nil) {
            NSError *err = nil;
            sHapticEngine = [[CHHapticEngine alloc] initAndReturnError:&err];
            if (err != nil) {
                sHapticEngine = nil;
                return;
            }
            sHapticEngine.autoShutdownEnabled = YES;
            sHapticEngine.resetHandler = ^{
                NSError *startErr = nil;
                [sHapticEngine startAndReturnError:&startErr];
            };
        }
        NSError *startErr = nil;
        [sHapticEngine startAndReturnError:&startErr];
    }
}

extern "C" {

void SortStreak_PlayImpactFallback(int style) {
    dispatch_async(dispatch_get_main_queue(), ^{
        UIImpactFeedbackStyle uiStyle = UIImpactFeedbackStyleLight;
        if (style == 1) uiStyle = UIImpactFeedbackStyleMedium;
        else if (style >= 2) uiStyle = UIImpactFeedbackStyleHeavy;
        UIImpactFeedbackGenerator *gen = [[UIImpactFeedbackGenerator alloc] initWithStyle:uiStyle];
        [gen prepare];
        [gen impactOccurred];
    });
}

void SortStreak_PlayAHAPJson(const char *ahapJsonCStr) {
    if (ahapJsonCStr == NULL) return;
    NSString *jsonStr = [NSString stringWithUTF8String:ahapJsonCStr];
    if (jsonStr == nil || jsonStr.length == 0) return;

    dispatch_async(dispatch_get_main_queue(), ^{
        if (@available(iOS 13.0, *)) {
            EnsureHapticEngine();
            if (sHapticEngine == nil) {
                SortStreak_PlayImpactFallback(1);
                return;
            }
            NSData *data = [jsonStr dataUsingEncoding:NSUTF8StringEncoding];
            NSError *err = nil;
            [sHapticEngine playPatternFromData:data error:&err];
            if (err != nil) {
                SortStreak_PlayImpactFallback(0);
            }
        } else {
            SortStreak_PlayImpactFallback(1);
        }
    });
}

}
