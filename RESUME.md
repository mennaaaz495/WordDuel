# Continue Word Duel in Unity

Open this project copy in Unity Hub with Editor 6000.0.40f1. Open `Assets/Scenes/WordDuelLibrary3D.unity` and press Play. Start a new solo match to try the saved changes.

## Quick context for the next session

Use the carde-6000.0.40f1 copy. Keep the original carde untouched. For a small task, read this section and only the files in the relevant row.

| Change | Start here |
|---|---|
| Pronunciation and microphone | Assets/Scripts/Audio/DuelVoice.cs and AzureTrial.cs (both providers), UI/PhonicsWheel.cs |
| Private desktop trial | Start-Lingolix.bat, lingolix_setup.pyw, speech_bridge.py and OfflineCoach/Lingolix-AR.md |
| Book, guided hints, private drafts | Assets/Scripts/Book/DuelCrafting.cs and BeginnerStudy.cs |
| Match rules | Assets/Scripts/Net/LocalDuelRules.cs, LocalDuelServer.cs and Assets/Scripts/Server/duel.py |
| Regression tests | Assets/Tests/Editor/LibraryTests.cs, LearningChecks.ps1 and OfflineCoach/QuickCheck.ps1 |

The local tool from [well-architected](https://github.com/DrHazemAli/well-architected/tree/50c09ef) is at ../WordDuel-Tools/wa-50c09ef/dist/cli.js. Run `node ../WordDuel-Tools/wa-50c09ef/dist/cli.js skills brief resilience-patterns` for the short decision guide. Run `./OfflineCoach/QuickCheck.ps1 -Topic "resilience for speech API retries timeouts quota and fallback"` for routing, a budget check and speech tests. Add -Brief only when needed. The JSON models the configured timeouts, not measured service latency. Update it if those limits change.

Lingolix remembers the player’s explicit words-only or words-and-sounds choice on Windows. The helper key remains session-only. Start the helper before Play. The speech screen distinguishes next-take mode from the actual grader of the last recording. A built-in sample scored 97/100. A simulated integration check used 83/100. Neither result measures the player's accuracy. Never copy a key into this file, the client or test fixtures. Keep the voice helper out of public builds. Arabic stays local with Lingolix. Only a player can decide to share new recordings. Check actual microphone performance separately.

## Saved work

- Hands cap at four cards. The computer asks for a letter and waits for your Yes or No before continuing. It avoids repeating a recent unsuccessful guess while your hand stays the same.
- The computer shows which sound it is recording and when it submits its attempt.
- Lost letters use consonant-plus-vowel recordings and spoken practice words. Won letters are used for written words, sentences, and the story. Sentence review gives grammar and verb-tense feedback.
- Recordings show one to five stars. Three stars can advance with feedback. Lower scores let you retry. The saved reference-audio checks passed for BE and rejected BA when BE was the target.
- The victory sequence includes offline story narration or a timed word highlight, match results, replay, story sharing, and rematch.

## Pick up here

1. Play a short solo match and check that both hands start with four cards, the computer waits for an answer, and you can follow its recording.
2. Try BE and BA with your microphone and see whether the scores and retry feedback feel fair. Reference recordings were checked; your microphone still needs a live test.
3. Complete one story and check the victory screen. If you plan to test online, restart the local Python server with this copy's saved server code before testing rematch.

The last multiplayer suite ran 54 Python tests. See OfflineCoach for speech checks. These are saved project changes. An in-progress Play Mode match is separate from the project files.
