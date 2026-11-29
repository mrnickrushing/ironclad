// Ironclad's iCloud locker (CloudLocker.cs): the save and its stamp in NSUbiquitousKeyValueStore. A save is a few
// kilobytes against the store's 1 MB; iOS carries it to the player's other devices in the background.
#import <Foundation/Foundation.h>

static NSUbiquitousKeyValueStore *IroncladLocker(void)
{
    return [NSUbiquitousKeyValueStore defaultStore];
}

static NSString *IroncladText(const char *utf8)
{
    return utf8 ? [NSString stringWithUTF8String:utf8] : @"";
}

extern "C" int ironclad_locker_open(void)
{
    // The store only works with an iCloud account signed in on this device.
    return [[NSFileManager defaultManager] ubiquityIdentityToken] != nil ? 1 : 0;
}

extern "C" void ironclad_locker_put(const char *key, const char *value)
{
    [IroncladLocker() setString:IroncladText(value) forKey:IroncladText(key)];
    [IroncladLocker() synchronize];
}

extern "C" char *ironclad_locker_get(const char *key)
{
    NSString *value = [IroncladLocker() stringForKey:IroncladText(key)];
    if (value == nil) return NULL;
    // Handed to Mono/IL2CPP, which frees it after copying the string.
    return strdup([value UTF8String]);
}

extern "C" void ironclad_locker_drop(const char *key)
{
    [IroncladLocker() removeObjectForKey:IroncladText(key)];
    [IroncladLocker() synchronize];
}

extern "C" void ironclad_locker_refresh(void)
{
    [IroncladLocker() synchronize];
}
