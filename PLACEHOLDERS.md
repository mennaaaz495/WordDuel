# Replaceable assets

## Audio

The interface cues, card and book sounds, victory fanfare, defeat sting, crowd cheer, three music beds, and quiet library ambience are generated locally by `Assets/Scripts/Audio/AudioManager.cs`. The ambience combines procedural fire, page rustle, and wood creaks. The Unity mixer asset is `Assets/Resources/DuelMixer.mixer`. Phonics examples and offline system narration use the Voice group where they play through Unity.

## Visual effects

Candle flames, halos, moonlight shafts, book runes, and zone pillars are procedural meshes. Stars, flying-card trails, dust, and victory fireworks use the project shaders and particle systems. The visual implementations are in `Assets/Scripts/VFX`. The crown and victory decorations use procedural meshes, particles, and UI shapes.
