# Project Overview
- **Game Title:** Word Duel 3D (existing Unity productName is Cards; do not rename unrelated project settings).
- **High-Level Concept:** A competitive educational letter-card game at a magic-library table. Players request letters, practice pronunciation after misses, and reuse earned letters to construct words, sentences and a story. This phase modernizes architecture and UI without replacing the authoritative rules or existing scene.
- **Players:** Player vs Computer and Online 1v1, both mandatory acceptance targets.
- **Inspiration / Reference Games:** Go-Fish-style letter requests; existing Word Duel fantasy HUD is the visual reference.
- **Tone / Art Direction:** Gold-blue fantasy library, cream/gold Georgia-like serif lettering, existing table, collector/penalty objects and decorative open grimoire retained.
- **Target Platform:** Existing StandaloneWindows64. Windows server with Python and installed English System.Speech is required for current solo audio. User selected existing external-server deployment: retain editor auto-start; builds use a configurable server address. Bundling Python or starting a server from the player is out of scope.
- **Screen Orientation / Resolution:** Landscape-first, Canvas Scaler Scale With Screen Size, reference 1920x1080, match width/height 0.5. Test legacy 1024x768 as well as wide/ultrawide and simulated safe areas. Mouse and touch support does not imply an Android/iOS release in this phase.
- **Render Pipeline:** URP, PC_RPAsset, Unity 6000.5.0f1; installed URP 17.5.0, uGUI 2.5.0, Input System 1.19.0 and Test Framework 1.7.0. Do not install rendering, AI, or tween packages.

## Decisions and boundaries
The user selected:
1. Preserve current review behavior: local vocabulary and Windows speech in solo, peer approval online. Introduce clean replaceable services; do not claim a grammar engine exists. An offline grammar implementation reports Unsupported for general grammar/coherence rather than falsely certifying submissions. Existing acceptance remains vocabulary/rule/peer based.
2. Public-information Computer difficulty: Normal preserves the existing choice algorithm; Easy weakens guessing; Hard uses own cards and public history, never hidden opponent cards.
3. Existing external-server deployment, not packaged local-server distribution.

Viable migration approaches: (A) incremental extraction with a temporary legacy UI consumer, recommended because each checkpoint remains playable; (B) parallel new-client replacement and one final switch, which isolates new code but duplicates session/recording logic and risks missing existing flows. Use A. uGUI is explicitly requested and installed; the loaded scene has no Canvas/EventSystem or UIDocument to preserve.

Scope includes all existing functional UI needed for end-to-end parity, not just the named new screens. No new 3D crafting-book interaction, elaborate card cinematics, cloud AI, multiplayer services, or new scoring system. Add event/tween foundations and the requested UI animations only. Never modify installed package source, compatibility guards or Unity-generated define symbols.

# Game Mechanics
## Core Gameplay Loop
Preserve server rules in duel.py: request A-Z, gain a won letter and one point on a hit, refill the other player's hand if the deck remains; a miss creates a lost letter and mandatory example-word pronunciation challenge. Approval of letter pronunciation awards two points and passes the turn. Won-word submissions require distinct letters and available pool counts; practice words use the lost pool and earn credit only after whole-word pronunciation. Sentences require a saved won word; stories require three distinct sentences and a saved sentence. Deck exhaustion plus empty hands enters Final; both players finish to enter Result.

Retain existing scoring, keep-turn option, reusable letters across different submissions, minimum length, duplicate checks, peer review and local-review rating bonuses. The minimum-three-letters toggle continues using the existing `hard` request property; introduce a separate `difficulty` field so Computer Hard never changes that rule accidentally.

Fair, legible difficulty supports learner competence (SDT); gold selection feedback and unambiguous turn cues connect input mechanics to readable game dynamics (MDA). Do not let presentation, hints or animation completion mutate rule state.

## Controls and Input Methods
- New Input System event-driven InputActions for A-Z selection, Enter submit and Esc deselection. Active backend was verified as Both; do not change it or introduce legacy polling for the new controls.
- One EventSystem with InputSystemUIInputModule; uGUI Button/Toggle/TMP_InputField controls support pointer, touch, navigation and submit.
- Suppress table shortcuts when typing room codes/server addresses/crafting text, while modal screens or pronunciation controls own focus, when not the local turn, during pending challenges, or outside Play. Esc first deselects the letter when in the asking context.
- A-Z pointer selection is separate from submission. Clear selection on successful dispatch/session change and when asking context becomes invalid. Wrong guesses are marked from server-confirmed local misses, not speculative clicks; reset on a new room/round, not on each turn.
- Room copy/paste uses clipboard; trim and validate code input. Preserve configurable server address in Settings and lobby connection flow.
- An empty-selection Ask button is visually disabled but uses a dedicated guarded pointer/submit feedback handler to shake and show 'Choose a letter first'. It never sends guess. True rule/network-disabled states are non-interactable; this resolves the otherwise contradictory disabled-button/feedback requirement.

# UI
## Hierarchy and responsive layout
Create `Assets/Prefabs/UI/DuelUIRoot.prefab`, integrated into the existing scene, with serialized references:
```
DuelUIRoot (Canvas, CanvasScaler, GraphicRaycaster)
  SafeAreaRoot
    ScreenRoot
      MainMenu
      Lobby
      Table
      Settings
      Tutorial
      Result
    ToastLayer
    LoadingOverlay
EventSystem (InputSystemUIInputModule; exactly one)
```
Use anchors/LayoutGroups and explicit layout constraints, not scaled IMGUI rectangles. Separate volatile HUD/toast graphics into appropriate child Canvases. Disable raycast targets on decorative art/text; keep intended interactive targets enabled. ScreenManager manages CanvasGroup fade, a slight slide, focus, and raycasts using unscaled time; duration defaults to 0.25 seconds. Settings behaves as an overlay with its invoking screen remembered; polling continues without pausing the match.

### MainMenu
```
                  WORD DUEL
          Play vs Computer [Easy Normal Hard]
          Create Online Room
          Room code [________] [Paste] [Join]
          [Keep turn on correct guess]
          [Minimum 3 letters]
          [Settings] [Tutorial] [Quit]
```
Defaults preserve current keep=true, minimum=2 and Normal bot. Online room rules are captured at create and displayed read-only after joining; settings must not imply an in-progress rule change. No AI toggle exposed in shipped UI; new requests always use ai=false and autoVoice=false. Existing server ai/judge code remains untouched.

### Lobby
Display selected endpoint, room code/copy, roster placeholders, options and waiting-for-opponent status. Enter Table when the authoritative phase becomes Play. Returning to menu closes the local session and stops polling, but does not claim to delete an existing server room (no leave/delete action exists).

### Table
```
[Room CODE Copy] [Avatar You / score] [VS] [Avatar Opponent / score]
[Deck count] [Your/Their turn] [1/2 or 2/2 + ping dot] [Gear]
                 [stacked toasts]
[Gold-blue asking panel]                     Existing 3D table
[A B C D E F G]
[H I J K L M N]
[O P Q R S T U]
[   V W X Y Z   ]
[Ask for Letter]
[Open crafting board]
```
Reuse Council, Desk, Status, Key, KeyLit and Ask textures. Retain their art framing while aligning independent text and hit regions responsively; do not distort or crop the Z-adjacent key. Four keyboard rows contain 7/7/7/5 keys, the last centered. Hover glow, pressed squash, selected golden ring, faint wrong-guess mark; shimmer only when submission is ready. Score text interpolates from its current displayed value to latest authoritative value and pops. Turn glow/pulse runs only for the local active turn and stops cleanly on phase/turn changes.

Player names initially use existing Player 1/Player 2 and Computer identities, not a new account system. Use non-null placeholder portraits if none exist. Roster number means joined seats (not verified online presence); ping dot means this client's measured connection quality using configurable RTT/error thresholds, not inferred opponent connectivity.

### Existing-flow parity within Table
Provide a challenge/review panel for letterVoice and wordVoice: prompts, start/stop recording, busy state, replay submitted WAV, listen-before-approve UI affordance, approve/reject and retry feedback. Preserve protocol and server authority; playback state is only an affordance, never authoritative approval logic. Keep a uGUI crafting panel with Won/Lost tabs, saved word/sentence displays, text editor and words/practice/sentences/story submission controls. Final always exposes crafting and Finish. Use ScrollRect for long lists/content and multiline story text, with correct viewport/content anchoring and non-conflicting layout sizing.

### Settings, Tutorial, Result
Settings includes server endpoint while not in session, master audio volume and return; expose appropriate presentation/accessibility settings only if required by existing/requested controls. Tutorial explains requests, misses/pronunciation, pool rules, crafting, review and final turns using local text. Result displays authoritative outcome, both scores and existing masteryReport/practiceReport plus return-to-menu; do not manufacture educational ratings.

### Notifications and loading
Top-center pooled toast stack; changed notices plus distinct repeated notices represented by event IDs. Show server errors separately without clearing valid state. 'Copied!' toast follows clipboard copy. Global in-flight overlay appears only after 300 ms, respects request identity and ends on completion/error/cancellation. Keep network double-submit protection immediate even before spinner visibility; suppress input stacking. Allow the overlay to render in either mode for polling too, but do not show it for ordinary fast polls.

### Fonts and placeholders
No project font or TMP font asset was found; current HUD creates Georgia/Times New Roman from OS at runtime. Inspect installed serif availability and licensing before creating a static Latin TMP font asset/materials. Prefer a licensed Georgia-like source; do not redistribute an unlicensed OS font file. If no distributable serif is available, use an explicitly documented TMP Essentials fallback so no reference is missing, and flag the serif replacement in PLACEHOLDERS.md and visual review. Avoid runtime AutoSize for scores/keyboard; keep font scale 1 and shared material presets. Do not silently substitute sans-serif as final art.

# Key Asset & Context
## Fully read existing sources
- `Assets/Scripts/Server/duel.py`: Room, Room.view(i), Room.act(i,d), Room.accept(points,note), Handler.do_POST. Handler already locks each room; state polls call computer.play in solo. JSON contains only the local hand, opponent hand count, opponent latest won/lost, scores, pending challenge and result reports.
- `Assets/Scripts/Server/computer.py`: `play(room)`, `review(q)` -> `(ok, rating, feedback)`, `speech(mode,text,audio=None)`. Imports english.txt; uses Speech.ps1. Preserve all these APIs and extend in place. Normal currently chooses from inferred available alphabet letters and cycles attempted guesses; final crafting uses NOUNS/templates.
- `Assets/Scripts/OnlineDuel.cs` and `DuelHud.cs`: same partial class, DTOs, HTTP POST, 0.8-second post-completion polling, recording/canonical WAV encoding, playback, table-material management and all IMGUI controls. Solo is a client alias for action=create with solo=true, not a distinct server action.
- `Assets/Scripts/Server/test_duel.py`, `Speech.ps1`, `README.md`; `Editor/DuelEditorServer.cs`; `DuelZoneCaption.cs`, `GrimoireDrift.cs` were also read.

## Verified scene and dependencies
- `Assets/Scenes/WordDuelLibrary3D.unity` references OnlineDuel and GrimoireDrift. OnlineDuel has 26 alphabet assets, four near slots, four far slots and 16 stack objects assigned; all four collector/penalty targets exist. Preserve these bindings and GUIDs.
- No scene Canvas/EventSystem exists, no project TMP font found, no DOTween asset found. Console baseline contains no errors/warnings.
- Existing HUD: `Assets/Resources/DuelHUD/{Council,Desk,Status,Key,KeyLit,Ask}.png`; use new sprite wrappers or import settings only after dependency/impact checks, preserving existing texture consumers during migration.
- Scene dependencies were inspected using AssetDatabase.GetDependencies; reverse scene/prefab references for migrated scripts were inspected. Python dependency tooling does not capture imports; explicitly preserve duel -> computer -> english.txt/Speech.ps1. Repeat dependency/impact analysis before each asset edit during implementation.

## Proposed files
Preserve script .meta GUIDs when moving existing assets via Unity-aware moves; leave editor bootstrap under an Editor folder and Server paths stable.
- `Scripts/Core`: DuelSettings.cs, DuelState.cs, DuelEvents.cs, GameStateStore.cs, DuelSessionController.cs, DuelTween.cs, PresentationQueue.cs, service contracts/capability DTOs.
- `Scripts/Net`: IDuelTransport.cs, HttpDuelTransport.cs, NetClient.cs, DuelProtocol.cs.
- `Scripts/UI`: ScreenManager.cs, SafeAreaLayout.cs, MainMenuView.cs, LobbyView.cs, TableHudView.cs, LetterKeyboardView.cs, LetterKeyView.cs, ChallengeView.cs, CraftingView.cs, SettingsView.cs, TutorialView.cs, ResultView.cs, ToastPresenter.cs, LoadingPresenter.cs; `Input/DuelUI.inputactions`.
- `Scripts/Table`: TablePresenter.cs and table bindings extracted from OnlineDuel; preserve foil material ownership/disposal and reusable slot meshes.
- `Scripts/Audio`: DuelAudioController.cs, existing WAV capture/playback extracted without changing server format; optional procedural UI sound factory.
- `Scripts/Book`: move GrimoireDrift with GUID intact; use DuelSettings for its existing tunable drift values if touched, preserving per-instance phase. No gameplay book feature added.
- `Scripts/VFX`: reserved for event consumers/placeholders when needed, not speculative VFX implementation.
- `Scripts/Server`: extend duel.py/computer.py; add `local_services.py` and `test_computer.py`/`test_local_services.py`, extend test_duel.py; retain english.txt/Speech.ps1 and editor startup command/path.
- `Assets/Settings/DuelSettings.asset`, `Assets/Prefabs/UI/...`, `Assets/UI/Fonts/...`, `Assets/UI/Placeholders/...`, `Assets/Tests/EditMode/...`, `Assets/Tests/PlayMode/...`, `Assets/PLACEHOLDERS.md`.
- Retain OnlineDuel as a slim composition/bootstrap component if that best preserves scene bindings; move it to Core only with GUID/reference preservation. Delete DuelHud/legacy methods only at the parity gate.

## State and event architecture
NetClient owns endpoint/session credentials and one serialized request lane. Preserve HTTP POST JSON and 0.8-second polling, configurable via DuelSettings. Suspend polling during microphone capture as current code does. Commands take priority over future polls; reject duplicate submissions rather than silently losing clicks. Use timeout, cancellation and session-generation identifiers; do not blindly retry non-idempotent create/guess/approve/submission actions. Never log tokens/audio payloads. Expose request lifecycle/connection events and sanitize missing DTO arrays.

GameStateStore accepts valid authoritative snapshots on Unity's main thread, keeps previous/current immutable data, and emits typed changes. Presentation subscribes to StateSynchronized/StateChanged plus specific events; NetClient never calls RenderTable. Input gates always use current authoritative state, not tween state.

The existing snapshot alone cannot distinguish repeated opponent captures, multiple events between polls, or all accepted/rejected submissions. Add backward-compatible monotonic room revision, event IDs, pending challenge IDs and a bounded event journal, emitted at authoritative mutation points under the existing room lock. Wrap/extract non-AI action instrumentation without editing the ai/judge branch or changing scoring. Events cover LetterWon, LetterLost, CardDrawn, TurnChanged, PendingChallengeStarted/Updated, SubmissionAccepted/Rejected, PhaseChanged, GameOver, and NoticeChanged. Preserve old JSON fields and old-client compatibility. `Room.view(i)` filters event payloads: no opponent private draws/hand letters, tokens or audio; a CardDrawn event for the other seat contains a count only. Record failed local-review attempts as rejection/feedback events, not illegal action errors.

Client compares snapshots and consumes unique journal IDs to recover intermediate transitions. Initial join/session sync displays current state without replaying historic rewards. Unchanged polls produce no duplicate events/toasts. If journal retention is exceeded or session changes, reconcile to the latest snapshot without inventing transitions. Store IDs/revision de-duplicate action responses vs polls and reject obsolete data. UI and table always eventually snap exactly to current state.

DuelTween provides unscaled coroutine interpolation, EaseOutBack, EaseInOutCubic, quadratic/cubic Bezier arcs and cancellation. PresentationQueue serializes conflicting work per visual channel with a settings-controlled backlog cap and latest-state reconciliation. Normal unchanged polls do not cancel animations; superseding state only cancels/rebases stale affected visuals. Score tweens rebase from displayed value; screen transitions stop old coroutines and restore deterministic focus/raycast states. Animation never calls server rule methods or decides points/turns.

DuelSettings centralizes all new presentation timings, slide distances, easing parameters, colors, pop/squash/pulse/shimmer amplitudes, volume, placeholder sound parameters, toast/spinner durations, RTT thresholds, polling/timeouts and queue limits. Room gameplay values stay authoritative on the server; Computer strategy configuration is separate server configuration, not trusted client-tunable game state.

## Offline interfaces
Create server-side `IGrammarChecker`, `IPronunciationJudge`, `ITextToSpeech`, `ISpellChecker` contracts using stdlib ABCs/typed result objects, with local implementations. Keep computer.review and computer.speech as compatibility facades delegating to them. Spell checker retains english.txt and rating behavior; pronunciation/TTS retains Windows Speech.ps1 and WAV contract; grammar checker explicitly reports limited/unsupported capability and does not change existing acceptance rules. Matching client capability/result DTOs expose truthful status, not duplicate authoritative checking.

No LLM, OpenAI, Whisper, cloud AI, model downloads or new cloud services. Existing Room.ai initialization/judge/toggle code path remains untouched; new UI and requests default/offline-lock it false. Keep mocked legacy AI regression tests, never make live requests. Speech dependency failures show actionable offline setup errors, never suggest enabling cloud AI as the shipped remedy and never approve fabricated audio. A procedural beep is an audio placeholder, not a substitute for intelligible phonics or TTS.

# Implementation Steps
Each numbered step is a commit-sized checkpoint with a playable solo and online flow. Stop and diagnose regressions before advancing; do not commit actual VCS changes unless requested.

1. **Baseline and contracts.** Re-read critical files; re-check dependencies, scene bindings, font licensing and package/input state. Run existing Python tests; capture current HUD/reference screenshots and a solo/online walkthrough. Add test fixtures/protocol DTOs and DuelSettings without changing active flow. Dependency: none.
2. **Extract transport/store behind legacy consumer.** Add NetClient/HttpDuelTransport/session controller/GameStateStore and lifecycle events. Refactor OnlineDuel in place to use them while retaining legacy UI and table behavior through a temporary event adapter. Preserve recording, error handling, request serialization and endpoint configuration. Tests for command/poll sequencing and initial/delta sync. Dependency: 1.
3. **Reliable server event metadata.** Extend Room/Handler with revisions, pending IDs and privacy-filtered bounded events, preserving existing fields/APIs and ai path. Connect journal recovery/de-duplication to store and migrate table rendering to TablePresenter event subscriptions. Verify duplicate letters and rapid transitions with two clients; old client protocol still works. Dependency: 2.
4. **Local-service seams and difficulty.** Extend computer.py without replacement; introduce offline contracts/implementations preserving review tuple and speech signature. Validate Easy/Normal/Hard request values server-side, default Normal. Normal retains current algorithm, Easy uses lower-information legal randomized guesses, Hard uses public capture/ask history and known own cards with stale-inference invalidation after draws. Feed strategies a restricted knowledge object, not room.p[0].hand; both can call existing Room.act through play. Keep final crafting behavior/templates unless necessary for safe termination. Verify no-hidden-information strategy tests and capability/dependency failure behavior. Dependency: 1,3.
5. **uGUI infrastructure and menus.** Create Canvas/EventSystem/root prefab, reusable controls, font/fallback asset, safe-area layout, ScreenManager, tween/queue, MainMenu/Lobby/Settings/Tutorial and corresponding input actions. Temporary serialized migration switch makes exactly one UI/input layer active. New-session routes reach the still-working table consumer during this checkpoint. Add placeholders and PLACEHOLDERS inventory. Dependency: 2,4.
6. **Table HUD and letter asking.** Recreate art/layout using uGUI/TMP, responsive 26 keys, guarded Ask, physical typing, clipboard/toasts, score count/pop, turn glow/pulse, deck/roster/ping and delayed loading overlay. Feed only store/lifecycle events. Preserve 3D table; explicitly test all 26 keys including X/Y/Z at target sizes. Legacy crafting/review may remain temporarily but never draw over the new same-purpose UI. Dependency: 3,5.
7. **Complete existing-flow UI parity.** Implement ChallengeView, CraftingView and ResultView; extract existing microphone/WAV/playback into Audio controller while preserving mono PCM16 16 kHz 0.1–12 s server contract and cleanup. Restore retry recording after local or peer rejection; current UI's retained-audio edge case must not hide retry controls. Test words -> sentences -> story, lost-word -> pronunciation, final Finish, review listening, results and return. Dependency: 6.
8. **Remove IMGUI and finalize folders.** Only after both-mode parity, remove OnGUI, GUILayout helpers, GUISkin/styles and temporary migration adapter/switch; retain slim OnlineDuel scene bootstrap as needed. Unity-aware moves preserve script GUIDs; do not change duel.py path used by editor. Route all new tunables via DuelSettings; retain decorative scene artwork/materials and unrelated shaders. Check serialized references and teardown/re-entry behavior. Dependency: 7 and parity tests passed.
9. **Acceptance and documentation.** Run full automated/manual matrix, Windows player build with external Python endpoint, screenshot comparisons, safe-area/touch checks, cleanup and performance sanity. Update README with actual offline capabilities, external-server requirements, difficulty policy, rule/difficulty distinction and no cloud configuration required; finish placeholder swap list. Dependency: 8.

# Verification & Testing
## Automated server checks
- `python -m unittest discover -s Assets/Scripts/Server -p "test_*.py"` from project root; existing test_duel tests remain passing, including mocked legacy AI test with zero live calls.
- Parameterize relevant rule tests for solo/online, both keep settings and minimum settings. Verify scoring, hit refill, misses, pending/retry, review permissions, practice deferred credit, sentence/story requirements, exhaustion/final/result, invalid session/room/action and malformed WAV.
- Test backward-compatible responses, revisions after real mutations, stable unchanged polls, event uniqueness/order/journal overflow, pending IDs across practice -> wordVoice, reject/retry, repeated identical notice/letter, and no opponent hand/draw/audio/token leakage.
- Bot tests retain computer.play/review/speech APIs; deterministic seeded strategy choices, default Normal, invalid difficulty, Easy/Hard progression and final termination. Replace hidden opposing hand while preserving bot knowledge and assert identical choice distribution; invalidate public negative inference after a draw. Mock speech for CI; separately run real Windows English speech synthesis/recognition.
- Missing Python, English speech/voice, unavailable word list or bad audio must produce controlled setup feedback without fake success or cloud fallback.

## Unity EditMode/PlayMode tests
- Store initial sync, immutable previous/current values, multiset counts for duplicate letters, event-ID replay, outdated response/session-generation rejection, changed vs unchanged notices, journal gap reconciliation, accepted/rejected/challenge/phase/gameover mapping.
- Fake IDuelTransport: HTTP/server errors, timeout, cancellation, queued command vs poll, no automatic non-idempotent retries, spinner under/over 300 ms, busy reset on all exit paths, no stale-session state updates.
- Presentation queue: overlapping channel events, unchanged poll while tween runs, superseding snapshot mid-animation, backlog cap, pause/settings, screen cancellation, score rebasing and deterministic snap to latest state.
- Input actions focus gating; empty-selection Ask emits feedback/no request; true disabled states send nothing; wrong-letter hints only after confirmed miss. Copy/paste and text editing do not accidentally trigger guesses.
- Validate exactly one EventSystem, CanvasScaler settings, GraphicRaycaster, all serialized references, 26 visible keys, safe area and scroll content sizing, listeners unsubscribed on disable/destroy. WAV edge lengths/channels and microphone/playback cleanup.

## Manual acceptance matrix (repeat at every playable checkpoint)
1. **Solo:** create Normal then Easy/Hard; hit/miss, Computer turn, microphone record/reject/retry/accept, Computer TTS and peer listen/review, won/lost crafting, sentences/story, Final and Result. English speech must be installed; dependency absence is a supported error state, not successful phonics.
2. **Online:** two instances on one endpoint, create/copy/join/paste, waiting roster, both seats taking turns, keep on/off, hit/refill/miss, both voice-review directions and rejection/retry, written/practice review, Final finish both seats and Result. Test LAN/remote-configured endpoint without adding a new hosting service.
3. **Network/presentation:** delayed response, connection failure/recovery, settings open during opponent changes, leave/re-enter local session, app focus changes, duplicate clicks, newer state during animation, repeated notices, no spinner flash under 300 ms. Ping dot/roster labels remain truthful.
4. **Visual/input:** compare old art composition with new UI at 1920x1080, 1280x720, 1024x768, 2560x1440 and 3440x1440; simulated notch safe area and touch; no clipped final keyboard row or overlap with HUD; readable serif/gold-blue style and labels; focus navigation, keyboard shortcuts and full multiline crafting text.
5. **Build/cleanup:** StandaloneWindows64 player connects to explicitly running external Python server; editor bootstrap remains editor-only. No missing references/console null errors, growing AudioClips/materials/listeners, overlapping animation glitches or runtime OnGUI in the migrated client. No network access to AI services in shipped/default flow.

## Definition of done
Both solo and online complete the full existing game through Result using uGUI/TMP only. The server remains authoritative, computer.py APIs remain intact, new presentation is event-driven/cancellable, tunables reside in DuelSettings, art is reused and every fallback is recorded with replacement instructions. Font/speech prerequisites and limited grammar capability are stated honestly; no incomplete flow is concealed by placeholders.
