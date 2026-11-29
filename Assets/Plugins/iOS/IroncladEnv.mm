// How this copy of Ironclad was installed. TestFlight and development installs carry a sandbox receipt; the App Store's
// doesn't. Telemetry.cs marks statistics from test installs so they never mix with players'.
#import <Foundation/Foundation.h>

extern "C" int ironclad_install_is_test(void)
{
    NSString *receipt = [[[NSBundle mainBundle] appStoreReceiptURL] lastPathComponent];
    return [receipt isEqualToString:@"sandboxReceipt"] ? 1 : 0;
}
