<p align="center">
  <img src="docs/combomaker-banner-dark.png" alt="ComboMaker: Everyone deserves a ComboBreaker!" width="820">
</p>

<p align="center">
  <a href="https://github.com/jadekitten/ComboMaker/releases/latest/download/ComboMaker.exe"><img alt="Download for Windows" src="https://img.shields.io/badge/PRESS_START-Download_for_Windows-ff7a00?style=for-the-badge&labelColor=b81000"></a>
  <a href="https://able-ware.com/combomaker"><img alt="able-ware.com" src="https://img.shields.io/badge/able--ware.com-ComboMaker-1e5ef0?style=for-the-badge&labelColor=0a2a9a"></a>
  <a href="LICENSE"><img alt="GPL-3.0" src="https://img.shields.io/badge/license-GPL--3.0-f2b82e?style=for-the-badge&labelColor=6b4300"></a>
</p>

<h3 align="center">One key. The whole special move.</h3>

Hadoken, Shoryuken, Sonic Boom, Spinning Piledriver, Scorpion's Spear: press one key and ComboMaker plays the exact inputs, frame by frame, on a virtual Xbox controller or your keyboard.

**Can't pull off a quarter-circle, a charge or a 360?** Maybe it's a disability, pain, a tremor, one-handed play, a keyboard instead of an arcade stick, or you just haven't built the muscle memory yet. None of that makes you less of a player. ComboMaker does the motion so you can play the game.

It's also a full **text expander**: type `btw ` anywhere in Windows and get "by the way ". The idea is the same both ways: a short input becomes the whole thing.

An [Able-Ware](https://able-ware.com) product by Sara Drew (jadekitten). Free and open source (GPL-3.0).

<p align="center">
  <img src="docs/screenshot-moves.png" alt="ComboMaker's Games page: the Street Fighter II set with its moves, each on a number key, and the move editor with an arrow pad, button chips and a preview of the inputs." width="860">
</p>
---

## 🥊 Round 1: special moves on one key

- **Ready-made Street Fighter II and Mortal Kombat II sets.** Switch one on and the number keys do the moves.
- **Virtual Xbox 360 controller** through the free ViGEmBus driver (one-click install from inside the app). Works with PC games, Steam, game collections and emulators that read controllers. Directions can go on the D-pad or the left stick.
- **Keyboard output** using scan codes, for MAME and other emulators or DirectInput games. No driver needed.
- **Fighting-game timing:** inputs are played at 60 frames a second, with 1 ms timer precision. Each step lasts 3 frames by default, and you can adjust that per game.
- **Facing left or right:** moves are written facing right and mirror automatically. A **switch key** flips sides mid-fight.
- **Bring your own controller:** pass your real Xbox-style pad through the virtual one, and the move keys add specials on top.
- **Charge moves, 360s, mashing, holds and simple combos**, all in standard numpad notation.
- **Per-game app limits**, so the number keys only do moves inside your game or emulator.
- **Safe by design:** holding a key never repeats a move, and moves can't pile up.

<p align="center"><img src="docs/screenshot-game-settings.png" alt="A game's settings: virtual controller or keyboard keys, D-pad or left stick, which way your character faces with a switch key, timing, and the button map." width="760"></p>

### Move notation

ComboMaker uses the numpad notation from fighting-game guides, written as if you face right:

```
7 8 9    ↖ ↑ ↗
4 5 6    ← · →        or U D F B, UF UB DF DB, N
1 2 3    ↙ ↓ ↘
```

| Write | Means |
|---|---|
| `2 3 6+HP` | down, down-forward, forward with heavy punch (fireball) |
| `6 2 3+HP` | dragon punch |
| `4:60 6+HP` | hold back for 60 frames (1 s), then forward with punch (charge) |
| `6 3 2 1 4 7 8+HP` | full circle (360) |
| `HP*6` | mash heavy punch 6 times |
| `B B LP` | back, back, low punch (taps are released between them) |
| `LK:240` | hold low kick for 4 seconds, then let go |
| `5:10` | wait 10 frames (neutral) |

The editor also has a clickable arrow pad and button chips, and it previews every move as arrows with its exact length.

### 🔥 Street Fighter II examples

| Key | Move | Inputs |
|---|---|---|
| 1 | Ryu / Ken: Hadoken | `2 3 6+HP` |
| 2 | Ryu / Ken: Shoryuken | `6 2 3+HP` |
| 3 | Ryu / Ken: Tatsumaki Senpukyaku | `2 1 4+MK` |
| 4 | Guile: Sonic Boom | `4:60 6+HP` |
| 5 | Guile / Chun-Li: Flash Kick / Spinning Bird Kick | `2:60 8+HK` |
| 6 | Chun-Li: Lightning Legs | `HK*6` |
| 7 | E. Honda / Blanka: Hundred Hand Slap / Electric Thunder | `HP*6` |
| 8 | Blanka / E. Honda: Rolling Attack / Sumo Headbutt | `4:60 6+HP` |
| 9 | Dhalsim: Yoga Flame | `6 3 2 1 4+HP` |
| 0 | Zangief: Spinning Piledriver | `6 3 2 1 4 7 8+HP` |

### 🐉 Mortal Kombat II examples

| Key | Move | Inputs |
|---|---|---|
| 1 | Scorpion: Spear | `B B LP` |
| 2 | Scorpion: Teleport Punch | `D B HP` |
| 3 | Sub-Zero: Ice Blast | `D F LP` |
| 4 | Sub-Zero: Slide | `B+LP+BL+LK` |
| 5 | Liu Kang: High Fireball | `F F HP` |
| 6 | Liu Kang: Flying Kick | `F F HK` |
| 7 | Liu Kang: Bicycle Kick | `LK:240` |
| 8 | Raiden: Teleport | `D U` |
| 9 | Raiden: Torpedo | `B B F` |
| 0 | Kung Lao: Hat Throw | `B F LP` |
| Q | Kitana: Fan Throw | `F F HP+LP` |

**Tested in MAME:** Ryu's Hadoken, Shoryuken and Tatsumaki in Street Fighter II, and Liu Kang's Flying Kick in Mortal Kombat II, came out from ComboMaker's virtual controller, with the game receiving every input on the intended frame. In MAME, use its default controller layout (A, B, X, Y, LB, RB = buttons 1 to 6) and match the game's Buttons list to it.

These are the commonly listed inputs. Versions, ports and button layouts differ, so if a move comes out as the wrong attack, match the game's **Buttons** list to your controls. Keyboard keys follow MAME's player 1 defaults. Some online games and tournaments don't allow macros, so check the rules before ranked play.

### 🕹️ Quick start: insert coin

1. Open ComboMaker and click **Games** (top left).
2. Pick **Street Fighter II** and switch it **On**. Install ViGEmBus if asked.
3. Under **Works in**, choose **Only in…** and add your game or emulator.
4. In the game, use the virtual controller as player 1. Pick Ryu and press `1`.

---

## ⌨️ Round 2: text phrases

- Type an abbreviation (`;addr`, `btw`, `;sig`) anywhere and get the full text: email, documents, chat, web forms.
- **Fields:** today's date and time in any format, the clipboard, where the cursor ends up, Enter and Tab, and **fill-ins** that ask you for a name or number as you type.
- **Open** a website, file or app from an abbreviation.
- **Folders** that work everywhere, only in chosen apps, or everywhere except chosen apps.
- **Expand straight away, or after a space or punctuation.** Only at the start of a word, matching your capitals (`Btw` becomes `By the way`), and Backspace right after an expansion undoes it.
- **Typing or pasting**, with your clipboard put back afterwards. Password boxes are skipped.
- An optional **typo-fix** folder (`teh` → `the`) with about 120 common fixes.
- **Moving from aBreevy8 or Breevy?** One click imports your abbreviations, folders and launchers, and turns their `%(cursor)`, `%(Input)`, `%(Key Enter)` and similar commands into ComboMaker fields.
- Import and export as JSON or CSV.

<p align="center"><img src="docs/screenshot-phrases.png" alt="The Phrases page: abbreviations such as btw, ;date and ;sig in a list, with the phrase editor, field buttons and a live preview." width="760"></p>

## 🏆 Bonus stage: everything else

- Dark and light mode, tooltips on everything, built-in help (F1), keyboard and screen-reader friendly.
- System tray, a pause shortcut (Ctrl+Alt+P by default), start with Windows, and restart as administrator for elevated apps.
- Private: everything stays on your PC in `%APPDATA%\ComboMaker\settings.json`. Nothing is sent anywhere.

## Requirements

**Download:** [ComboMaker.exe](https://github.com/jadekitten/ComboMaker/releases/latest/download/ComboMaker.exe), a single file with no installer. Run it from anywhere; it lives in the system tray.


- Windows 10 or 11 (64-bit) with the [.NET 8 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/8.0)
- For virtual-controller macros: [ViGEmBus](https://github.com/nefarius/ViGEmBus/releases) (the app can install it for you)

## Building

```
dotnet build -c Release
```

## Support

- Email: support@able-ware.com
- Like it? [Buy me a coffee on Ko-fi](https://ko-fi.com/saradrew847). Completely optional.
- More Able-Ware: [TurboKey](https://github.com/jadekitten/TurboKey) (turbo and autofire for any key or button) and [KeyGrip](https://github.com/jadekitten/keygrip).

## License

ComboMaker is free software under the [GNU General Public License v3.0](LICENSE). Copyright © 2026 Sara Drew (jadekitten).

ViGEmBus and Nefarius.ViGEm.Client are by Nefarius Software Solutions. Street Fighter, Mortal Kombat and the character and move names belong to their respective owners; ComboMaker isn't affiliated with or endorsed by Capcom, Warner Bros. or NetherRealm. The logo is original artwork in the spirit of classic arcade titles.
