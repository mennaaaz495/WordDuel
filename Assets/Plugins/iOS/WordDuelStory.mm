#import <AVFoundation/AVFoundation.h>
#import <objc/runtime.h>
static AVSpeechSynthesizer *duelSpeech;
static NSInteger duelCharacter = -1;
static char duelOffsetKey;
@interface DuelSpeechDelegate : NSObject<AVSpeechSynthesizerDelegate>
@end
@implementation DuelSpeechDelegate
- (void)speechSynthesizer:(AVSpeechSynthesizer *)synthesizer willSpeakRangeOfSpeechString:(NSRange)range utterance:(AVSpeechUtterance *)utterance {
    NSNumber *base = objc_getAssociatedObject(utterance, &duelOffsetKey);
    if (base) duelCharacter = base.integerValue + (NSInteger)range.location;
}
@end
static DuelSpeechDelegate *duelDelegate;
extern "C" int DuelStoryAvailable(void) {
    return [AVSpeechSynthesisVoice voiceWithLanguage:@"en-US"] != nil;
}
extern "C" void DuelStorySpeak(const char *story, float rate, float pitch, float pause, float volume) {
    if (!story) return;
    if (!duelSpeech) {
        duelSpeech = [[AVSpeechSynthesizer alloc] init];
        duelDelegate = [[DuelSpeechDelegate alloc] init];
        duelSpeech.delegate = duelDelegate;
    }
    duelCharacter = -1;
    [duelSpeech stopSpeakingAtBoundary:AVSpeechBoundaryImmediate];
    NSString *text = [NSString stringWithUTF8String:story];
    NSRegularExpression *sentences = [NSRegularExpression regularExpressionWithPattern:@"[^.!?]+[.!?]*" options:0 error:NULL];
    for (NSTextCheckingResult *part in [sentences matchesInString:text options:0 range:NSMakeRange(0, text.length)]) {
        NSString *rawLine = [text substringWithRange:part.range];
        NSString *line = [rawLine stringByTrimmingCharactersInSet:NSCharacterSet.whitespaceAndNewlineCharacterSet];
        if (line.length == 0) continue;
        AVSpeechUtterance *utterance = [AVSpeechUtterance speechUtteranceWithString:line];
        objc_setAssociatedObject(utterance, &duelOffsetKey, @(part.range.location + [rawLine rangeOfString:line].location), OBJC_ASSOCIATION_RETAIN_NONATOMIC);
        utterance.voice = [AVSpeechSynthesisVoice voiceWithLanguage:@"en-US"];
        utterance.rate = AVSpeechUtteranceDefaultSpeechRate * rate;
        utterance.pitchMultiplier = pitch;
        utterance.volume = volume;
        utterance.postUtteranceDelay = pause;
        [duelSpeech speakUtterance:utterance];
    }
}
extern "C" int DuelStorySpeaking(void) { return duelSpeech.isSpeaking; }
extern "C" int DuelStoryCharacter(void) { return (int)duelCharacter; }
extern "C" void DuelStoryStop(void) { [duelSpeech stopSpeakingAtBoundary:AVSpeechBoundaryImmediate]; }
