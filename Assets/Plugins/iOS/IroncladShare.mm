// The share sheet for "Tell a friend" in Settings (Handbill.cs): Ironclad's line and store link, editable before sending.
#import <UIKit/UIKit.h>

extern "C" UIViewController *UnityGetGLViewController(void);

extern "C" void ironclad_share_text(const char *text)
{
    if (text == NULL) return;
    NSString *words = [NSString stringWithUTF8String:text];
    dispatch_async(dispatch_get_main_queue(), ^{
        UIViewController *top = UnityGetGLViewController();
        while (top.presentedViewController != nil) top = top.presentedViewController;
        UIActivityViewController *sheet = [[UIActivityViewController alloc] initWithActivityItems:@[words] applicationActivities:nil];
        // On an iPad the sheet is a popover and needs somewhere to point.
        sheet.popoverPresentationController.sourceView = top.view;
        sheet.popoverPresentationController.sourceRect = CGRectMake(CGRectGetMidX(top.view.bounds), CGRectGetMidY(top.view.bounds), 1, 1);
        sheet.popoverPresentationController.permittedArrowDirections = 0;
        [top presentViewController:sheet animated:YES completion:nil];
    });
}
