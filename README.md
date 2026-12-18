# Night Shift

A first-person psychological horror game for Windows, made in Unity.

It is 11:52 p.m. on 14 November 2026. You stop at Corner Mart for milk, bread and batteries, eight minutes before closing. You pay, the lights die, and the cashier is gone. The receipt the till prints by itself is dated 14 November 1989.

Something is in the store with you. She cannot see you. She can hear you.

## How it plays

- **She hunts by sound.** Walking can be heard from 6 metres, running from 14, and anything you throw from 18. Standing still is silent, but if she walks into you, she has you.
- **Running will not save you.** She gets faster the closer she gets and the longer she hears you run. Only a thrown object pulls her away, and every throw fools her for a little less time.
- **You always have too little.** You can carry 3 things to throw. Batteries are your light, and when your pockets are empty, the last thing you can throw.
- **3 lives.** Lose them all and the night starts again.
- **Puzzles.** Codes are hidden in the story. The cold room code changes every night.

## Controls

| Action | Keyboard and mouse | Controller |
|---|---|---|
| Move | W A S D | Left stick |
| Look | Mouse | Right stick |
| Run | Shift | LT, or click the left stick |
| Pick up, open, read, hide | E or left click | A |
| Throw | Right click | RT |
| Torch | F | Y |
| Read your notes again | Tab | View |
| Pause | Esc | Menu |

## Opening the project

1. Install **Unity 6000.6.0f1** with Unity Hub.
2. Clone this repository. It uses [Git LFS](https://git-lfs.com) for some large files, so install that first.
3. Open the folder in Unity Hub.
4. Open `Assets/NightShift/Store.unity` and press Play.

The store is built by an editor script, `Assets/NightShift/Editor/StoreBuilder.cs`. The game code is in `Assets/NightShift/Scripts`. It uses the Universal Render Pipeline, the Input System and AI Navigation.

## Credits

- Ghost based on "Ghost Girl Slendrina" by DemonKun (sketchfab.com/demonkun222), used under [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/). Shape, texture, scale and movement were changed for this game.
- Sound effects from opengameart.org and freesound.org, all CC0. The full list is in `Assets/NightShift/Resources/Sfx/SOUND_SOURCES.txt`.
- Spoken lines were made with the Windows voice Microsoft Zira and then processed.
