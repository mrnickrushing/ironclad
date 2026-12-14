// Ironclad: Sign in with Google on iPhone and iPad (GoogleKey.cs). Google's page opens in ASWebAuthenticationSession,
// the system's own sign-in window, which keeps its cookies away from the game and hands back only the redirect for the
// game's iOS client. The code in it is traded by GoogleKey; this file only shows the window and reports what came back.
#import <AuthenticationServices/AuthenticationServices.h>
#import <UIKit/UIKit.h>

extern "C" UIViewController* UnityGetGLViewController();
extern "C" void UnitySendMessage(const char* obj, const char* method, const char* msg);

@interface IroncladWindowSpot : NSObject <ASWebAuthenticationPresentationContextProviding>
@end

@implementation IroncladWindowSpot
- (ASPresentationAnchor)presentationAnchorForWebAuthenticationSession:(ASWebAuthenticationSession*)session
{
    UIWindow* shown = UnityGetGLViewController().view.window;
    return shown ?: UIApplication.sharedApplication.windows.firstObject;
}
@end

static ASWebAuthenticationSession* ironcladWindow;
static IroncladWindowSpot* ironcladSpot;

extern "C" void IroncladGoogleWindowOpen(const char* page, const char* scheme, const char* listener)
{
    NSString* who = [NSString stringWithUTF8String:listener];
    NSURL* address = [NSURL URLWithString:[NSString stringWithUTF8String:page]];
    if (address == nil) { UnitySendMessage(who.UTF8String, "WindowShut", "failed"); return; }
    ironcladWindow = [[ASWebAuthenticationSession alloc] initWithURL:address
                                                   callbackURLScheme:[NSString stringWithUTF8String:scheme]
                                                   completionHandler:^(NSURL* came, NSError* problem) {
        dispatch_async(dispatch_get_main_queue(), ^{
            if (came) UnitySendMessage(who.UTF8String, "WindowAnswer", came.absoluteString.UTF8String);
            else UnitySendMessage(who.UTF8String, "WindowShut",
                                  problem.code == ASWebAuthenticationSessionErrorCodeCanceledLogin ? "cancelled" : "failed");
            ironcladWindow = nil;
        });
    }];
    if (!ironcladSpot) ironcladSpot = [IroncladWindowSpot new];
    ironcladWindow.presentationContextProvider = ironcladSpot;
    if (![ironcladWindow start]) { ironcladWindow = nil; UnitySendMessage(who.UTF8String, "WindowShut", "failed"); }
}
