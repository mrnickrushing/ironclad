// Taptic feedback: a light tap for a button, a firmer one for an upgrade, the "success" pattern for a milestone; and the
// firebox's own feel: a rigid knock for a perfect shovel (harder with the streak), a soft one for a good shovel, the
// warning pattern for a clinker, a heavy thump when the safety valve lifts, a tick while the gauge is near the top.
#import <UIKit/UIKit.h>

extern "C" {
void REHapticImpact(int style) {
    UIImpactFeedbackGenerator *g = [[UIImpactFeedbackGenerator alloc] initWithStyle:(style <= 0 ? UIImpactFeedbackStyleLight : style == 1 ? UIImpactFeedbackStyleMedium : UIImpactFeedbackStyleHeavy)];
    [g prepare];
    [g impactOccurred];
}
// style: 0 light, 1 medium, 2 heavy, 3 soft, 4 rigid; intensity 0..1.
void REHapticImpactAt(int style, float intensity) {
    UIImpactFeedbackStyle st = style == 1 ? UIImpactFeedbackStyleMedium : style == 2 ? UIImpactFeedbackStyleHeavy : style == 3 ? UIImpactFeedbackStyleSoft : style == 4 ? UIImpactFeedbackStyleRigid : UIImpactFeedbackStyleLight;
    UIImpactFeedbackGenerator *g = [[UIImpactFeedbackGenerator alloc] initWithStyle:st];
    [g prepare];
    [g impactOccurredWithIntensity:(intensity < 0 ? 0 : intensity > 1 ? 1 : intensity)];
}
void REHapticSuccess() {
    UINotificationFeedbackGenerator *g = [[UINotificationFeedbackGenerator alloc] init];
    [g prepare];
    [g notificationOccurred:UINotificationFeedbackTypeSuccess];
}
void REHapticWarning() {
    UINotificationFeedbackGenerator *g = [[UINotificationFeedbackGenerator alloc] init];
    [g prepare];
    [g notificationOccurred:UINotificationFeedbackTypeWarning];
}
void REHapticTick() {
    UISelectionFeedbackGenerator *g = [[UISelectionFeedbackGenerator alloc] init];
    [g prepare];
    [g selectionChanged];
}
}
