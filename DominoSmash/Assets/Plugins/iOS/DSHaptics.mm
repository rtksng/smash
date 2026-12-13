// Domino Smash — iOS haptics bridge for Gameplay/Feedback/Haptics.cs (IosHaptics).
// UIKit feedback generators; every call is a no-op on devices without a Taptic Engine.
// Called from the Unity main thread, which is the UIKit main thread on iOS.

#import <UIKit/UIKit.h>

static UIImpactFeedbackGenerator* DSImpactGenerators[3];
static UINotificationFeedbackGenerator* DSNotificationGenerator;
static UISelectionFeedbackGenerator* DSSelectionGenerator;

static UIImpactFeedbackGenerator* DSImpactGenerator(int style)
{
    if (style < 0) style = 0;
    if (style > 2) style = 2;
    if (DSImpactGenerators[style] == nil)
    {
        UIImpactFeedbackStyle uiStyle = style == 0 ? UIImpactFeedbackStyleLight : style == 1 ? UIImpactFeedbackStyleMedium : UIImpactFeedbackStyleHeavy;
        DSImpactGenerators[style] = [[UIImpactFeedbackGenerator alloc] initWithStyle:uiStyle];
    }
    return DSImpactGenerators[style];
}

extern "C"
{
    // style: 0 light, 1 medium, 2 heavy
    void DSHaptics_Impact(int style)
    {
        UIImpactFeedbackGenerator* generator = DSImpactGenerator(style);
        [generator impactOccurred];
        [generator prepare];
    }

    // type: 0 success, 1 warning, 2 error
    void DSHaptics_Notify(int type)
    {
        if (DSNotificationGenerator == nil) DSNotificationGenerator = [[UINotificationFeedbackGenerator alloc] init];
        UINotificationFeedbackType uiType = type == 0 ? UINotificationFeedbackTypeSuccess : type == 1 ? UINotificationFeedbackTypeWarning : UINotificationFeedbackTypeError;
        [DSNotificationGenerator notificationOccurred:uiType];
        [DSNotificationGenerator prepare];
    }

    void DSHaptics_Selection(void)
    {
        if (DSSelectionGenerator == nil) DSSelectionGenerator = [[UISelectionFeedbackGenerator alloc] init];
        [DSSelectionGenerator selectionChanged];
        [DSSelectionGenerator prepare];
    }
}
