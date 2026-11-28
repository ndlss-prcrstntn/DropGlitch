#import <Foundation/Foundation.h>
#import <CoreAudio/CoreAudio.h>
#import <AudioToolbox/AudioToolbox.h>

static NSString *DeviceName(AudioDeviceID id) {
    AudioObjectPropertyAddress addr = {kAudioDevicePropertyDeviceNameCFString, kAudioObjectPropertyScopeGlobal, kAudioObjectPropertyElementMain};
    CFStringRef name = NULL; UInt32 size = sizeof(name);
    if (AudioObjectGetPropertyData(id, &addr, 0, NULL, &size, &name) != noErr || !name) return @"?";
    NSString *s = (__bridge_transfer NSString *)name;
    return s;
}
static NSString *DeviceUID(AudioDeviceID id) {
    AudioObjectPropertyAddress addr = {kAudioDevicePropertyDeviceUID, kAudioObjectPropertyScopeGlobal, kAudioObjectPropertyElementMain};
    CFStringRef uid = NULL; UInt32 size = sizeof(uid);
    if (AudioObjectGetPropertyData(id, &addr, 0, NULL, &size, &uid) != noErr || !uid) return nil;
    return (__bridge_transfer NSString *)uid;
}
static BOOL HasOutput(AudioDeviceID id) {
    AudioObjectPropertyAddress addr = {kAudioDevicePropertyStreams, kAudioDevicePropertyScopeOutput, kAudioObjectPropertyElementMain};
    UInt32 size = 0;
    AudioObjectGetPropertyDataSize(id, &addr, 0, NULL, &size);
    return size > 0;
}

int main(int argc, const char * argv[]) {
    @autoreleasepool {
        AudioObjectPropertyAddress addr = {kAudioHardwarePropertyDevices, kAudioObjectPropertyScopeGlobal, kAudioObjectPropertyElementMain};
        UInt32 size = 0;
        AudioObjectGetPropertyDataSize(kAudioObjectSystemObject, &addr, 0, NULL, &size);
        UInt32 count = size / sizeof(AudioDeviceID);
        AudioDeviceID *ids = malloc(size);
        AudioObjectGetPropertyData(kAudioObjectSystemObject, &addr, 0, NULL, &size, ids);

        NSString *bhUID = nil, *phonesUID = nil, *speakersUID = nil;
        for (UInt32 i = 0; i < count; i++) {
            if (!HasOutput(ids[i])) continue;
            NSString *name = DeviceName(ids[i]);
            NSString *uid = DeviceUID(ids[i]);
            NSLog(@"OUT device: %@ uid=%@", name, uid);
            NSString *l = name.lowercaseString;
            if ([l containsString:@"blackhole"]) bhUID = uid;
            else if ([l containsString:@"airpods"]) phonesUID = uid;
            else if ([l containsString:@"speakers"] || [l containsString:@"динамики"] || [l containsString:@"macbook"]) speakersUID = uid;
        }
        free(ids);

        if (!bhUID) { NSLog(@"BlackHole not found"); return 1; }
        NSString *hearUID = phonesUID ?: speakersUID;
        if (!hearUID) { NSLog(@"No headphones/speakers found"); return 2; }
        NSLog(@"Using hear=%@ + BlackHole", hearUID);

        // If already exists, just set as default
        NSString *aggName = @"DropGlitch Hear+Capture";
        NSString *aggUID = @"com.dropglitch.hear-capture";

        NSDictionary *desc = @{
            @(kAudioAggregateDeviceNameKey): aggName,
            @(kAudioAggregateDeviceUIDKey): aggUID,
            @(kAudioAggregateDeviceIsPrivateKey): @NO,
            // stacked = multi-output style (same clock master, mirrors output)
            @(kAudioAggregateDeviceIsStackedKey): @YES,
            @(kAudioAggregateDeviceMainSubDeviceKey): hearUID,
            @(kAudioAggregateDeviceSubDeviceListKey): @[
                @{ @(kAudioSubDeviceUIDKey): hearUID },
                @{ @(kAudioSubDeviceUIDKey): bhUID },
            ],
        };

        AudioDeviceID aggId = kAudioDeviceUnknown;
        OSStatus st = AudioHardwareCreateAggregateDevice((__bridge CFDictionaryRef)desc, &aggId);
        if (st != noErr) {
            NSLog(@"CreateAggregate failed %d — may already exist, trying lookup", (int)st);
        } else {
            NSLog(@"Created aggregate id=%u", aggId);
        }

        // Find by UID / name and set default output
        addr.mSelector = kAudioHardwarePropertyDevices;
        size = 0;
        AudioObjectGetPropertyDataSize(kAudioObjectSystemObject, &addr, 0, NULL, &size);
        count = size / sizeof(AudioDeviceID);
        ids = malloc(size);
        AudioObjectGetPropertyData(kAudioObjectSystemObject, &addr, 0, NULL, &size, ids);
        AudioDeviceID target = kAudioDeviceUnknown;
        for (UInt32 i = 0; i < count; i++) {
            NSString *name = DeviceName(ids[i]);
            NSString *uid = DeviceUID(ids[i]);
            if ([uid isEqualToString:aggUID] || [name isEqualToString:aggName]) {
                target = ids[i];
                break;
            }
        }
        free(ids);
        if (target == kAudioDeviceUnknown) {
            NSLog(@"Could not find aggregate after create");
            return 3;
        }

        addr.mSelector = kAudioHardwarePropertyDefaultOutputDevice;
        st = AudioObjectSetPropertyData(kAudioObjectSystemObject, &addr, 0, NULL, sizeof(target), &target);
        if (st != noErr) { NSLog(@"Set default output failed %d", (int)st); return 4; }

        // Keep BlackHole as default INPUT for the tap
        // Find BlackHole input device id
        addr.mSelector = kAudioHardwarePropertyDevices;
        size = 0;
        AudioObjectGetPropertyDataSize(kAudioObjectSystemObject, &addr, 0, NULL, &size);
        count = size / sizeof(AudioDeviceID);
        ids = malloc(size);
        AudioObjectGetPropertyData(kAudioObjectSystemObject, &addr, 0, NULL, &size, ids);
        for (UInt32 i = 0; i < count; i++) {
            NSString *name = DeviceName(ids[i]);
            if ([name.lowercaseString containsString:@"blackhole"]) {
                AudioObjectPropertyAddress inAddr = {kAudioHardwarePropertyDefaultInputDevice, kAudioObjectPropertyScopeGlobal, kAudioObjectPropertyElementMain};
                AudioObjectSetPropertyData(kAudioObjectSystemObject, &inAddr, 0, NULL, sizeof(ids[i]), &ids[i]);
                NSLog(@"Default input -> %@", name);
                break;
            }
        }
        free(ids);

        NSLog(@"OK: default output -> %@", aggName);
    }
    return 0;
}
