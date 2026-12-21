// ComboMaker - one key does the whole move; a few letters type the whole phrase.
// Copyright (C) 2026 Sara Drew (jadekitten)
// SPDX-License-Identifier: GPL-3.0-or-later
//
// This program is free software: you can redistribute it and/or modify it under the terms of the
// GNU General Public License as published by the Free Software Foundation, either version 3 of the
// License, or (at your option) any later version.
//
// This program is distributed in the hope that it will be useful, but WITHOUT ANY WARRANTY; without
// even the implied warranty of MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE. See the GNU
// General Public License (LICENSE file) for more details, or <https://www.gnu.org/licenses/>.

using System.Collections.Generic;

namespace ComboMaker
{
    public sealed class HelpTopic
    {
        public string Id { get; set; }
        public string Title { get; set; }
        public string Glyph { get; set; }
        /// <summary>
        /// Light markup, one block per line: "## " sub-heading, "- " bullet, "1. " numbered step, "$ " copyable text,
        /// "! " tip box, anything else a paragraph. Inline **bold** and `code` are supported.
        /// </summary>
        public string Body { get; set; }

        /// <summary>Also what screen readers announce for the topic list.</summary>
        public override string ToString() => Title;
    }

    /// <summary>All in-app help. Keep in sync with README.md.</summary>
    public static class HelpContent
    {
        public static readonly List<HelpTopic> Topics = new List<HelpTopic>
        {
            new HelpTopic { Id = "start", Title = "Getting started", Glyph = "\uE768", Body = @"
ComboMaker does two things, both built on one idea: **a short input becomes the whole thing.**
- **Game macros:** one key does a whole special move. Press `1` and Ryu throws a Hadoken; press `2` for a Shoryuken; Scorpion's Spear, Guile's Sonic Boom and Zangief's 360° Spinning Piledriver are one key each. ComboMaker plays the exact inputs, frame by frame, on a virtual Xbox controller or the keyboard. Ready-made **Street Fighter II** and **Mortal Kombat II** sets are included.
- **Text phrases:** type a short **abbreviation** anywhere in Windows (email, documents, chat, web forms) and ComboMaker types the full **phrase** for you. Type `btw` then a space, and it becomes “by the way ”.
! Can't do a quarter-circle, a charge or a 360 motion, whether that's a disability, pain, a one-handed setup or just a keyboard that hates you? That's what game macros are for. **Everyone deserves a ComboBreaker!**
## Your first game macro
1. Click **Games** at the top left, then pick **Street Fighter II**.
2. Switch the game **On** (the examples start off). If ComboMaker asks, install the free **ViGEmBus** driver.
3. Start your game, pick the virtual controller as player 1, and choose Ryu or Ken.
4. Press `1` for a Hadoken. Press your **Switch key** (or the **← Left** button) when you end up on the right side of the screen.
See **Game macros** and **Move notation** for more.
## Your first phrase
1. Click **New phrase** (or press Ctrl+N).
2. Type the **abbreviation**, e.g. `;addr`. Short and unusual works best.
3. Type the **phrase** it should become, e.g. your address. Enter makes a new line.
4. Switch to any app, type `;addr` and a space. Done.
! Nothing expands while you type inside ComboMaker itself, so you can edit safely.
## The main screen
- **Title bar:** the **EXPANDING / PAUSED** pill turns everything on or off (its shortcut is shown inside it), then the dark/light switch, Help and Settings.
- **Left:** the **Phrases / Games** switch, then search, **All phrases** and your folders (or your games).
- **Middle:** the phrases in the selected folder. A warning sign means a phrase needs attention.
- **Right:** the editor for the selected phrase, with a live preview of what you'll get.
- **Status bar:** how many phrases are ready, the app you're typing in, and how much typing ComboMaker has saved you.
ComboMaker comes with a few example phrases in **My phrases**. Change or delete them freely.
## Requirements
- Windows 10 or 11 (64-bit) with the .NET 8 Desktop Runtime.
- For game macros on a virtual controller: the free ViGEmBus driver (ComboMaker can install it).
" },

            new HelpTopic { Id = "macros", Title = "Game macros (special moves)", Glyph = "\uE7FC", Body = @"
A **game macro** turns one key into a whole input sequence: a fireball motion, a dragon punch, a charge move, a 360, button mashing, or a short combo. Press the key in your game and ComboMaker plays the inputs with fighting-game timing (60 frames a second), exactly the same every time.
! No shame here. Special moves are hard for lots of reasons: limited hand movement, tremor, arthritis, pain, one-handed play, a keyboard instead of a stick, or just not having the muscle memory yet. ComboMaker does the motion so you can play the game.
## How it fits together
- **Games** (left): each game has its own buttons, moves, timing and settings. Switch a game off to stop its keys working.
- **Moves** (middle): each has a **key** and its **inputs**, shown as arrows, like `↓ ↘ →+HP`.
- **Editor** (right): name, key, inputs (type them or click the arrow pad and button chips), a preview of what it presses and how long it takes, and a **Test** button that plays the move after a 3-second countdown.
## Where the inputs go
- **Virtual controller:** ComboMaker adds a virtual Xbox 360 controller (needs the free **ViGEmBus** driver; there's an install button). Works with PC games, Steam, game collections and emulators that read controllers. Directions go on the D-pad or the left stick.
- **Keyboard keys:** ComboMaker presses the game's own keys, using scan codes that emulators like MAME and DirectInput games read. No driver needed. Set the four direction keys and each button's key.
## Which way you're facing
Moves are written as if you're on the left, facing right. When you're on the right, choose **← Left** and forward and back swap automatically, so a Hadoken still goes towards your opponent. Set a **Switch key** to flip sides mid-fight with one press.
## Playing with your own controller too
Turn on **Also play with my real controller**. ComboMaker copies your real Xbox-style controller into the virtual one, and the move keys add special moves on top. Pick the virtual controller in the game, or hide the real one with HidHide (Able-Ware's **TurboKey** can set that up) so the game doesn't see two pads.
## Good to know
- Limit each game to its .exe with **Works in → Only in…**, so the number keys type normally everywhere else.
- Holding a move key doesn't repeat it, and pressing another while one plays is ignored, so moves never pile up.
- If a move doesn't come out, raise **Timing** a frame or two (emulators, input lag and online play may need it), and check the button map matches the game. Some arcade games run slower than 60 frames a second (Mortal Kombat II runs at about 55), so they need 4 frames per step.
- **MAME:** its default controller layout is A, B, X, Y, LB, RB for buttons 1 to 6. Pick **Virtual controller** and set each button to match, for example in Street Fighter II: LP = A, MP = B, HP = X, LK = Y, MK = LB, HK = RB.
- Moves only come out when your character can act: not while being hit, blocking or in the air.
- The **EXPANDING / PAUSED** pill and its shortcut pause macros too. **Game macros on** (under the games list) switches off macros alone.
- Online play: some games and services don't allow macros. Check the rules before using them in ranked or tournament play.
" },

            new HelpTopic { Id = "notation", Title = "Move notation", Glyph = "\uE8D3", Body = @"
Inputs use **numpad notation**, the standard used by fighting-game guides. Think of the number pad as a joystick, written as if you face right:
$ 7 8 9    ↖ ↑ ↗
$ 4 5 6    ← · →
$ 1 2 3    ↙ ↓ ↘
You can also write `U`, `D`, `F` (forward), `B` (back), `UF`, `UB`, `DF`, `DB` and `N` (neutral), as Mortal Kombat guides do, or paste arrows.
## Building a move
- **Steps** are separated by spaces: `2 3 6` is down, down-forward, forward.
- **+ presses together:** `6+HP`, or `LP+LK` for two buttons at once.
- **:N holds** a step for N frames (60 = one second): `4:60 6+HP` charges back, then forward and punch.
- **Mash** a button with `*N`: `HP*6` presses it 6 times.
- **5:N waits** (neutral) between parts of a combo: `2+LK 5:10 2 3 6+HP`.
- Button names are the short names in the game's **Buttons** list. Rename them or add more as you like.
## Common motions
- Quarter circle forward (fireball): `2 3 6+HP`
- Quarter circle back: `2 1 4+MK`
- Dragon punch: `6 2 3+HP`
- Half circle back: `6 3 2 1 4+HP`
- Full circle (360): `6 3 2 1 4 7 8+HP`
- Charge back, then forward: `4:60 6+HP`
- Charge down, then up: `2:60 8+HK`
- Tap moves (Mortal Kombat): `B B LP`, `D F LP`, `F F HP`
- Hold and release: `LK:240` (hold for 4 seconds, then let go)
! The preview under the inputs shows the move as arrows and how long it takes. Each step lasts the game's **Timing** (3 frames, about 50 ms, by default) unless you give it `:N`.
" },

            new HelpTopic { Id = "examples", Title = "Street Fighter II & Mortal Kombat II", Glyph = "\uE7FC", Body = @"
ComboMaker includes two ready-made games. They start **off**: open **Games** (top left), pick one and switch it **On**. Move keys are the number keys along the top of the keyboard.
## Street Fighter II
For Street Fighter II and its Champion Edition, Turbo and Super versions. Buttons: LP MP HP (punches) and LK MK HK (kicks).
- `1` Ryu / Ken: Hadoken `2 3 6+HP`
- `2` Ryu / Ken: Shoryuken `6 2 3+HP`
- `3` Ryu / Ken: Tatsumaki Senpukyaku `2 1 4+MK`
- `4` Guile: Sonic Boom `4:60 6+HP`
- `5` Guile / Chun-Li: Flash Kick / Spinning Bird Kick `2:60 8+HK`
- `6` Chun-Li: Lightning Legs `HK*6`
- `7` E. Honda / Blanka: Hundred Hand Slap / Electric Thunder `HP*6`
- `8` Blanka / E. Honda: Rolling Attack / Sumo Headbutt `4:60 6+HP`
- `9` Dhalsim: Yoga Flame `6 3 2 1 4+HP`
- `0` Zangief: Spinning Piledriver `6 3 2 1 4 7 8+HP` (get close first)
## Mortal Kombat II
Arcade Mortal Kombat II. Buttons: HP (high punch), LP (low punch), HK, LK and BL (block). B means back, away from your opponent.
- `1` Scorpion: Spear `B B LP`
- `2` Scorpion: Teleport Punch `D B HP`
- `3` Sub-Zero: Ice Blast `D F LP`
- `4` Sub-Zero: Slide `B+LP+BL+LK`
- `5` Liu Kang: High Fireball `F F HP`
- `6` Liu Kang: Flying Kick `F F HK`
- `7` Liu Kang: Bicycle Kick `LK:240`
- `8` Raiden: Teleport `D U`
- `9` Raiden: Torpedo `B B F`
- `0` Kung Lao: Hat Throw `B F LP`
- `Q` Kitana: Fan Throw `F F HP+LP`
## Button layouts
- **Keyboard keys** use MAME's player 1 defaults: arrows to move; Left Ctrl, Left Alt, Space, Left Shift, Z, X for buttons 1 to 6.
- **Controller:** Street Fighter II uses X Y RB for punches and A B RT for kicks, like most Capcom collections; Mortal Kombat II uses Y and X for high and low punch, B and A for high and low kick, and RB to block.
! Versions and ports differ, and anyone can remap buttons. If a move comes out as the wrong attack, match the **Buttons** list to your game's controls.
## Other games
Click **Add a game… → Empty game**, set its buttons, and write moves in **Move notation**. It works for other fighting games, beat 'em ups, or anything where a sequence is hard to input.
" },

            new HelpTopic { Id = "phrases", Title = "Phrases", Glyph = "\uE8D2", Body = @"
Each phrase has:
- **Abbreviation:** what you type. No spaces. It can contain punctuation, like `;sig`, `.eml` or `addr1`.
- **Name (optional):** a label for the list, never typed. Handy for phrases that start with a field, like `{date}`.
- **When typed:** **Type a phrase** (the usual), or **Open a website or app** (see that topic).
- **Phrase:** the text you get. It can be many lines long and include **fields**, like today's date or a fill-in box.
- **On / off:** switch a phrase off to keep it without it expanding.
- **Match capitals exactly:** see “Capitals”.
## Buttons on a phrase
- **Move to folder**, **Duplicate** and **Delete** sit to the right of the abbreviation.
## Choosing good abbreviations
- Start with a symbol you rarely type before a word: `;` `,` `.` or `/`. Then `;sig` can never fire by accident.
- Or use letters plus a number, like `addr1`.
- If two phrases share an abbreviation, both show a warning and only one expands.
## Capitals
With **Match the capitals I type** on (Settings), one phrase covers every style:
- `btw` → by the way
- `Btw` → By the way
- `BTW` → BY THE WAY
Turn on **Match capitals exactly** for a phrase that must only fire with the capitals you saved, e.g. `NY` but not `ny`. Its text is then never changed.
" },

            new HelpTopic { Id = "fields", Title = "Fields: date, fill-ins and more", Glyph = "\uE70F", Body = @"
Fields are placeholders in curly brackets that ComboMaker fills in when the phrase expands. Click a button under the phrase box to add one, or type it yourself.
- `{date}`: today's date in your Windows format. `{date:d MMMM yyyy}` gives “20 December 2026”; `{date:dddd}` gives the day name.
- `{time}`: the time now. `{time:HH:mm}` gives 24-hour time.
- `{clipboard}`: whatever text is on the clipboard, pasted as plain text.
- `{cursor}`: where the text cursor ends up after expanding, instead of at the end. Great for “Dear {cursor},”.
- `{fill:Question}`: ComboMaker asks you to type something each time, e.g. `{fill:Customer name}`. Use the same question twice and you're only asked once. Add a default answer with `=`: `{fill:City=Leeds}`.
- `{enter}` and `{tab}`: press Enter or Tab, e.g. to move between boxes in a web form.
## Examples
$ Hi {fill:Name},{enter}{enter}{cursor}{enter}{enter}Thanks,{enter}Sara
$ Meeting notes, {date:dddd d MMMM}
## Date and time formats
Common codes: `d` day, `dd` day with leading zero, `ddd` short day name, `dddd` day name, `M`/`MM` month number, `MMM` short month name, `MMMM` month name, `yy`/`yyyy` year, `h`/`hh` 12-hour, `H`/`HH` 24-hour, `mm` minutes, `tt` AM/PM.
! To type a real curly bracket, double it: `{{` and `}}`.
" },

            new HelpTopic { Id = "open", Title = "Open a website or app", Glyph = "\uE8A7", Body = @"
A phrase can open something instead of typing. Choose **Open a website or app** in the editor, then enter:
- a website: `able-ware.com` or `https://mail.google.com`
- a folder: `C:\Users\you\Documents`
- a file or program: use **Browse…**, or type something like `notepad.exe`
When you type the abbreviation, ComboMaker erases it and opens the target. The space or punctuation you typed after it is not added.
" },

            new HelpTopic { Id = "folders", Title = "Folders and apps", Glyph = "\uE8B7", Body = @"
Folders group your phrases. Select a folder on the left, then click **Folder** above its list for its settings:
- **Folder name** and an **On** switch. Switching a folder off stops all its phrases, without deleting anything.
- **Works in:**
- **Every app** (the default).
- **Only in…**: phrases expand only in the apps you add. Good for work replies that only belong in Outlook or a help-desk app.
- **All except…**: phrases expand everywhere except the apps you add. Good for keeping phrases out of games or code editors.
- **Expands:** **As in Settings**, **Immediately** or **After space**, for just this folder.
- **Delete** removes the folder and its phrases.
**Add app** lists the apps that are open now; pick one, or **Browse for .exe** for one that isn't running. Apps are matched by their program file name (shown as name.exe), so it works wherever the program is installed.
**All phrases** shows every phrase from every folder in one list. New phrases made there go into the folder of the selected phrase.
" },

            new HelpTopic { Id = "when", Title = "When phrases expand", Glyph = "\uE916", Body = @"
## After space (the default)
Type the abbreviation, then a **space, Enter, Tab or punctuation**. ComboMaker replaces the abbreviation and keeps the character you typed, so `btw,` becomes “by the way,”.
This never fires in the middle of a word and lets you have abbreviations that start other abbreviations (`ad` and `addr`).
## Immediately
The abbreviation changes the moment you type its last character. Fewer keystrokes, but:
- an abbreviation that's the start of another (`ad`, `addr`) means the longer one can never be typed; ComboMaker warns you.
- letters-only abbreviations can fire inside ordinary words, so start them with `;` or `,`.
You can choose per folder too (Folder settings → Expands). The built-in typo fixes always wait for a space.
## Only at the start of a word
On by default: `btw` inside “abtw” is left alone. Abbreviations that start with punctuation, like `;sig`, work anywhere.
## Undo with Backspace
If a phrase expands when you didn't want it to, press **Backspace** straight away: the phrase is erased and your abbreviation (and the space) come back. Any other key first, and Backspace works normally again.
## Pause everything
Click the **EXPANDING** pill, use the tray menu, or press the pause shortcut (Ctrl+Alt+P unless you change it in Settings).
" },

            new HelpTopic { Id = "insert", Title = "Typing vs pasting", Glyph = "\uE77F", Body = @"
ComboMaker can put a phrase in two ways (Settings → How text is inserted):
- **Type:** sends each character like a keyboard would. Works almost everywhere, including apps that block pasting. Very long phrases take a moment.
- **Paste:** puts the phrase on the clipboard, presses Ctrl+V, then **puts back whatever was on your clipboard before**. Instant, even for pages of text.
- **Auto (recommended):** types phrases up to 200 characters, pastes longer ones.
Keys you press while a phrase is going in are held back and typed straight after it, so nothing ends up in the middle.
! Some chat apps send the message when Enter is pressed, so a phrase with several lines may be sent early when typed. Use Paste in those apps.
" },

            new HelpTopic { Id = "typos", Title = "Typo fixes", Glyph = "\uE8FB", Body = @"
Settings → **Add common typo fixes** creates a **Common typos** folder that corrects about 120 frequent English misspellings as you type, such as `teh` → the, `recieve` → receive and `dont` → don't.
- They only fix whole words, after you type a space or punctuation.
- Capitals follow what you typed: `Teh` → The.
- It's an ordinary folder: switch it off, delete phrases you don't want, or add your own.
- Press Backspace straight after a fix to undo it.
" },

            new HelpTopic { Id = "data", Title = "Import, export and backups", Glyph = "\uE8B5", Body = @"
Everything is saved automatically, as you type, to a file on your PC (Settings shows where; click it to open the folder).
## Back up or move to another PC
Settings → **Back up (export .json)** saves every folder and phrase. On the other PC, **Import…** that file.
## Coming from aBreevy8 or Breevy
Settings → **Import from aBreevy8 / Breevy** finds their abbreviations on this PC and copies them in, folders and all (if both are installed, pick one or both). You can also **Import…** any `.bvy` file, such as an export or one of their automatic backups.
- Abbreviations, replacement text, descriptions (as the phrase name), folders and subfolders, and switched-off folders come across.
- Launcher abbreviations and `%(Launch …)` become **Open a website or app** phrases.
- `%(cursor)` becomes **Cursor**, `%(Input name)` and `%(Fill name)` become **Fill-in** fields, `%(Key Enter)` and `%(Key Tab)` become **Enter** and **Tab**, and `%(Clipboard)` becomes **Clipboard**.
- Bold/italic/underline, key presses and delays are left out; other commands (such as date maths) are kept as text so you can replace them with ComboMaker fields. A message after importing says if any were found.
- aBreevy8 and Breevy themselves aren't changed. Switch off their expanding (or close them) once you've moved over, so the two don't both expand.
## Spreadsheets and other text expanders
**Import…** also reads **CSV** files (comma, semicolon or tab separated). Either:
- no header: column 1 abbreviation, column 2 phrase, column 3 name (optional); or
- a header row with columns named like `abbreviation`, `phrase` (or `text`, `expansion`, `replacement`), `name` and `folder`.
Most text expanders, including TextExpander and AutoHotkey tools, can export to CSV, or you can build the list in Excel or Google Sheets.
**Export .csv** saves all phrases as Folder, Abbreviation, Phrase, Name, ready for a spreadsheet.
! Importing only adds. Nothing you already have is replaced; a folder with the same name is imported as “… (imported)”.
" },

            new HelpTopic { Id = "privacy", Title = "Privacy and safety", Glyph = "\uE72E", Body = @"
To spot abbreviations, ComboMaker has to watch what you type. Here's exactly what it does with that:
- It keeps only the **last few characters** you typed, **in memory**, and forgets them whenever you click, switch windows, use arrow keys or press a shortcut.
- What you type is **never saved to disk, logged, or sent anywhere**. ComboMaker has no internet features at all, apart from links you click yourself.
- **Password boxes are skipped** (Settings → Never expand in password boxes, on by default).
- Nothing expands while ComboMaker's own window is in front.
- Your phrases are stored in a plain file in your Windows profile, readable only by your account. Don't put passwords in phrases.
ComboMaker is open source (GPL-3.0), so anyone can check this in the code.
" },

            new HelpTopic { Id = "keys", Title = "Keyboard and accessibility", Glyph = "\uE765", Body = @"
ComboMaker is built to be used without a mouse and with assistive technology.
- **Tab / Shift+Tab** move between controls; a blue ring shows where you are.
- **Ctrl+N** new phrase · **Ctrl+F** search · **Esc** clears the search or leaves Settings/Help · **F1** Help.
- **Ctrl+Alt+P** (changeable) pauses or resumes expanding from any app.
- Every control has a name for screen readers and a tooltip that explains it.
- Works with on-screen keyboards, switch access and voice typing that types characters: abbreviations typed through them expand too.
- Dark, light or follow-Windows themes, all meeting WCAG AA contrast.
Fewer keystrokes means less strain: ComboMaker counts the characters it has saved you in the status bar.
" },

            new HelpTopic { Id = "settings", Title = "Settings", Glyph = "\uE713", Body = @"
- **When phrases expand:** After space or Immediately; Only at the start of a word; Match the capitals I type; Backspace undoes an expansion.
- **How text is inserted:** Auto, Type or Paste; Never expand in password boxes.
- **Pause / resume shortcut:** click, then press the keys. It needs Ctrl, Alt or Win, unless it's an F-key, Pause or Scroll Lock. Right-click to remove it.
- **Appearance:** Dark, Light or System.
- **Windows:** Start with Windows (starts quietly in the tray), Start in the tray, Keep working in the tray when I close the window, and **Restart as administrator**.
- **Your phrases:** Import, Back up, Export .csv, Add common typo fixes, and how many expansions and characters ComboMaker has saved you.
" },

            new HelpTopic { Id = "trouble", Title = "Troubleshooting", Glyph = "\uE90F", Body = @"
## A phrase doesn't expand
- Is the pill showing **EXPANDING**? Is the phrase **On**, and its folder **On**?
- Does the folder's **Works in** setting include the app you're typing in? The status bar shows the app's name.
- Does the phrase show a warning sign? Select it to read why.
- With **After space**, you need to type a space or punctuation after the abbreviation.
- With **Only at the start of a word**, a letter just before the abbreviation stops it.
- If you clicked or used the arrow keys in the middle of typing the abbreviation, type it again.
## It doesn't work in one particular app
- If that app runs **as administrator** (many games' launchers, some admin tools), Windows blocks other apps from typing into it. Settings → **Restart as administrator**.
- Some apps ignore typed Unicode characters. Try Settings → How text is inserted → **Paste**.
- Some apps block pasting. Use **Type**.
## Letters go missing or arrive in the wrong order
- Use **Paste** for that app, or Auto.
## Expands when I don't want it to
- Press Backspace straight away to undo.
- Use **After space**, keep **Only at the start of a word** on, or start the abbreviation with `;`.
- Limit the folder to certain apps, or exclude an app (Folder → Works in).
## Still stuck?
Email Able-Ware support with what you tried and which app you were typing in.
@email
" },

            new HelpTopic { Id = "about", Title = "About & license", Glyph = "\uE946", Body = @"
@brand
ComboMaker is an **Able-Ware** product, made by **Sara Drew (jadekitten)**. Able-Ware makes small, free tools that make computers and games easier to control.
@website
Questions or problems: email support@able-ware.com
@email
## License
ComboMaker is free software: you can redistribute it and/or modify it under the terms of the **GNU General Public License, version 3** or (at your option) any later version.
It is distributed in the hope that it will be useful, but **without any warranty**; without even the implied warranty of merchantability or fitness for a particular purpose.
@license
## Say thanks
ComboMaker is free and always will be. If it saves you time or strain and you'd like to support more Able-Ware apps, a coffee is very welcome.
@donate
" },
        };
    }
}
