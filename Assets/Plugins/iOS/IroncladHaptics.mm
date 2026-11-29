// Ironclad's footplate feel: impact knocks of five weights (light, medium, heavy, soft, rigid) at a strength, and three
// signals (success, warning, the selection tick). Called from Haptics.cs.
#import <UIKit/UIKit.h>

static UIImpactFeedbackStyle IroncladWeight(int kind)
{
    switch (kind)
    {
        case 1: return UIImpactFeedbackStyleMedium;
        case 2: return UIImpactFeedbackStyleHeavy;
        case 3: return UIImpactFeedbackStyleSoft;
        case 4: return UIImpactFeedbackStyleRigid;
        default: return UIImpactFeedbackStyleLight;
    }
}

extern "C" void ironclad_footplate_knock(int kind, float strength)
{
    dispatch_async(dispatch_get_main_queue(), ^{
        UIImpactFeedbackGenerator *knock = [[UIImpactFeedbackGenerator alloc] initWithStyle:IroncladWeight(kind)];
        [knock prepare];
        [knock impactOccurredWithIntensity:fmaxf(0.f, fminf(1.f, strength))];
    });
}

extern "C" void ironclad_footplate_signal(int note)
{
    dispatch_async(dispatch_get_main_queue(), ^{
        if (note == 2)
        {
            UISelectionFeedbackGenerator *tick = [[UISelectionFeedbackGenerator alloc] init];
            [tick prepare];
            [tick selectionChanged];
            return;
        }
        UINotificationFeedbackGenerator *signal = [[UINotificationFeedbackGenerator alloc] init];
        [signal prepare];
        [signal notificationOccurred:(note == 1 ? UINotificationFeedbackTypeWarning : UINotificationFeedbackTypeSuccess)];
    });
}
