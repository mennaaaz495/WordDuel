# WordDuel

Unity card game for English, Arabic, Spanish and Mandarin. Players collect cards, practice pronunciation, then build words, sentences and stories.

## Open the project

1. Install Git LFS and run `git lfs install` before cloning.
2. Clone the repository and run `git lfs pull` from its root.
3. Open the repository folder in Unity Hub with Unity **6000.0.40f1**. Allow Unity to restore packages and import assets.
4. Open the **WordDuelLibrary3D** scene and press Play. Choose the course from the main menu. Change the interface and translation language in Settings → Display.

## Services and testing

- Solo play uses the local game logic. Windows speech model files are in [OfflineCoach/win](OfflineCoach/win). See the [speech setup guide](OfflineCoach/Lingolix-AR.md) for optional cloud scoring. Never commit API keys.
- For multiplayer see [server instructions](Assets/Scripts/Server/README.md).
- Run the EditMode tests in Unity Test Runner. Additional checks are in [LearningChecks.ps1](LearningChecks.ps1).

Unity regenerates Library, Temp and local editor settings. This repository contains the project source and assets, not release installers.
