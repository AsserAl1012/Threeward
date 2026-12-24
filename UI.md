# How Threeward looks

Dark graphite, hairline edges, and one brass colour that appears **only** where something is
live or where something commits. Nothing else on a Windows desktop looks quite like it, and
almost all of it lives in two files: the colours in `src/PassVault.Core/Config/Look.cs`, and
everything made from them in `src/PassVault.App/Styles.xaml`.

That is the default look. `look.scheme` swaps the colours and nothing else — see
[Colour schemes](#colour-schemes). The user picks one on [the settings screen](#the-settings-screen).

Threeward was called PassVault until version 1.0.2. The code keeps that name — namespaces,
project folders (`src/PassVault.App` and the rest) and the brand files — so the paths here are
right as they are.

## Which app this is about

This file is the **Windows app** (`src/PassVault.App`, WPF). Everything below is about it.

The **Linux window app** (`src/PassVault.Linux`, Avalonia) does not have this look. It is
plain Avalonia with its Fluent 2 theme: light or dark as the desktop is (or as `look.theme`
says), text at `look.font_size`, and one window — the unlock screen, then the vault, then the
unlock screen again on lock. Only with a `look.scheme` does it take its colours from the same
place as the Windows app. Its settings screen is a pane in that window. It has the same rules for
switches as [the one here](#the-settings-screen) and the same choices, but one: **Window** (as the
desktop, dark or light) in place of **Status bar**. Every box and button there has a spoken name for
screen readers.
Why it uses X11 when a screen reader is on is in [DESIGN.md](DESIGN.md#wayland-first-x11-for-screen-readers).

The **terminal app** (`threeward` with nothing after it) is Terminal.Gui, all from the keyboard:
`/` search, `c` copy password, `u` copy username, `r` show, `n` new, `e` edit, `d` delete,
Ctrl+L lock, `q` quit. In the edit screen Ctrl+S saves, Cancel leaves, and Esc only says how to
leave — it is Terminal.Gui's quit key, and pressed there it once closed the whole app.

## The rules

**One accent, one meaning.** Brass `#D8A249` means *this is live* or *this commits*. It is not
decoration and it is never a warning. Danger is red, success is green, everything else is grey.

**Ink on brass is `#0E0F12`, never white.** White on brass is 2.29:1 — unreadable. Near-black on
brass is 8.38:1. (A scheme picks near-black or white, whichever reads better on its own accent.)

**Nothing overshoots.** No BackEase, no ElasticEase, no BounceEase, anywhere. Travel never
exceeds 10px. Text is never scaled in a movement — WPF scaled text goes blurry. (`look.font_size` does
enlarge whole windows, once, as they are made: see [Type](#type).) Only what is inside an unlock drawing
may do more: see [Motion](#motion).

**A switch shows all its choices, with the one that is on lit.** Never one button whose text changes.
See [the settings screen](#the-settings-screen).

**Colours are declared as `<Color>` first, brushes derived from them.** A brush handed out by
StaticResource is shared and frozen; animating it throws *"Cannot animate on an immutable object
instance"*. Templates that animate a colour mint their own brush from the Color.

**Nothing goes in `App.xaml`: the colours are in `Look.cs` and the styles in `Styles.xaml`.** A style
takes its colours once, as it is read, and keeps them. So `App.Paint` puts the colours of the look in
place first and only then loads `Styles.xaml` — as the app starts, and again when the settings screen
has saved a new look. It was tried the other way round, with colours and styles in one file: the band
and the pins followed the scheme, while Save, the picked row and every background stayed as they were.

**Animate Opacity, a brush's Color, and RenderTransform. Never Width, Height, Margin or
BorderThickness** — those force a full measure-and-arrange pass every frame. Where a border
appears to thicken on focus, it is a second always-present 2px Border fading its Opacity.

**Disabled uses explicit colours, never Opacity.** Fading a whole Border drags its label towards
invisible and reads as a rendering bug rather than a state.

## Colours

| Token | Hex | Used for |
|---|---|---|
| Void | `#0E0F12` | window background |
| Surface | `#15171B` | panels, list, detail pane |
| Raised | `#1C1F24` | inputs, buttons, top bar |
| Hover | `#1C1F24` | a row under the mouse |
| Active | `#23272E` | the picked row, a button under the mouse |
| Press | `#121419` | a button being pressed |
| Hairline | `#2A2E35` | every resting 1px border |
| Bevel | `#3E444D` | 1px top-edge highlight |
| Accent | `#D8A249` | live, or commits |
| InkOnAccent | `#0E0F12` | the label on a brass button |
| Danger | `#EC6A60` | errors |
| Success | `#4FB286` | stick connected, saved |

Text contrast, worst case (on Active `#23272E`): primary `#E8EAED` 12.4:1, secondary `#9AA1AB`
5.8:1, accent 6.6:1, danger 4.9:1, success 5.7:1 — all pass AA. Disabled `#5D646E` is 2.5:1 and
deliberately fails; WCAG exempts inactive controls, and anything darker stops reading as "off".

## Colour schemes

The table above is the default look: `Look.Standard` in `src/PassVault.Core/Config/Look.cs`. Every
other `look.scheme` is worked out in the same file, which both window apps use. The names and what
they look like are in [MANUAL.md](MANUAL.md#colours).

**A scheme is five colours** — background, text, accent, danger, success — in one line of
`Look.Schemes`. One function works out the other eighteen from them, in the same steps the default
look takes from Void towards its text. Four things do not follow the default look:

- **On a light background, panels go towards white**, not towards the text. A step darker looks dirty
  there, not raised. A row under the mouse does go a step darker, because Raised hardly shows on a
  panel that is nearly white itself.
- **Black with white text gets strong lines** — that is `contrast`. Whoever picks it needs to see
  where a box ends, not only what is in it.
- **Not every accent can do what brass does**: lighter under the mouse, darker when pressed. A very
  bright one, or one with a white label, goes darker and then darker still. One that is nearly black
  goes lighter and then lighter still.
- **A colour of the user's own** (`"#2FA37C"`, `"light #C2456B"`) becomes the accent, with a breath
  of it in the background and the text. If it is itself a red or a green, danger or success moves
  round the colour wheel, away from it: a red Save beside a red Delete is asking for the wrong click.
  Success moves 35 degrees and danger 30. Five more, and danger would be nearly the brass of the
  default look.

**It can be read because the code sees to it, not because somebody looked.** These hold on Void,
Surface, Raised, Hover, Active and all four washes of the band:

| | At least |
|---|---|
| Text | 7:1 |
| Secondary text | 4.5:1 |
| Accent, danger, success — they are all used as text | 4.5:1 |
| The label on an accent button, also under the mouse and pressed | 4.5:1 |
| Disabled text — dimmer on purpose, but still there | 2.5:1, in `contrast` 4.5:1 |

A colour that falls short is made lighter or darker until it passes, and no further.
`LookTests` checks this for every scheme, for 2,640 colours somebody could type, and for the default
look too. It also checks that a row and a button change under the mouse, and again when picked or
pressed.

**To add a scheme**, add its line to `Look.Schemes` and its name to `Settings.Template` and the
manual, run the tests, and then look at it — the tests say it can be read, not that it is beautiful.
`true` in its line makes it free for everybody, as `paper` and `contrast` are. `false` means it comes
with a licence, as a colour of the user's own does. "Eight more colour schemes" then becomes nine: a
test points at `LicenceText.Adds`, and LICENCE.md, the manual and the website say it too. The settings
screens make a card for it by themselves. But there are twelve cards now, four in a row: one more is
one more row, and the Windows settings window, which cannot scroll, has to be made higher for it.

**The rest that has to follow a scheme**, on Windows: the title bar gets the window's own colour, so
that the two are one (Windows 10 cannot do that: there it is only dark or light, as the scheme is).
Logos and letter marks change with the tile behind them (below). Selected text has 30% of the accent
over it — at Windows' own 40%, the letters in `mono` were down to 3.65:1. And the list of sticks in the
recovery window has rows of ours. The default look keeps what it had: Windows' own dark title bar, the
40%, and Windows' rows in that list.

**Three things Windows draws as if every window were light**: tooltips, the right-click menu of a text
box, and the dotted line round whatever the keyboard is on. They have our colours in every look, the
default one too. A button gets a 2px ring in the accent instead of the line — outside it, so that it
shows round a filled one too.

## The settings screen

`SettingsWindow.xaml`, a window of its own over the vault window. The gear in the top bar opens it,
between **Back up** and **Lock**; there is none on the unlock screen. How it saves, and what happens
when the vault locks behind it, is in
[DESIGN.md](DESIGN.md#the-settings-screen-and-a-new-look-without-a-restart). This is how it looks, and
why.

- **A switch shows all its choices, with the one that is on lit** — **Left | Right**, never one button
  whose text changes. A button that says "List on the right" can mean that it is there, or that pressing
  it puts it there. Lit is grey plus a bar in the accent, like the picked row in the list. Brass over a
  whole button stays with **Save**, the one that commits.
- **Every card is painted in the colours of its scheme.** Only the ring round it belongs to the look the
  app has now: the accent round the one that is on, grey under the mouse. A small coffee cup marks the
  ones that come with the licence. It is a `Glyph`, and the name for a screen reader says it in words.
- **Your own colour** is a box and a rainbow, and each follows the other. Every place on the rainbow has
  the same strength and lightness, those of `#2FA37C`, which reads well on dark and on light. For any
  other colour there is the box.
- **The preview is a drawing of the vault window, not the window itself** (`LookPreview.xaml`), with
  brushes of its own. The rest of the screen keeps the look the app has, so Save and Cancel can be found
  whatever is being tried. **Whoever changes the vault window changes the drawing too.**
- **It has a second page: the moment your vault opens.** That one is not a copy. It has the pins and the
  player of the unlock window itself, in the look being tried. Something picked at **While unlocking** or
  **Movement** brings it up and plays it once: two seconds of waiting, then the end. After that it stands
  still. Anything else that is picked brings the vault page back.
- **The unlock drawings are cards with only a name**, and the cup. What one looks like is in the preview
  right above them, and it moves there. Eight small pictures beside each other would say less.
- **Messages** come between those cards and the buttons: what was not saved, why, and what to do.
- **For the keyboard and for screen readers**, Tab goes from group to group and the arrow keys pick
  inside one. The ring for the keyboard goes inside a switch, and outside the ring of a card, so the two
  can be told apart. Every choice says what it is for: "List of credentials: right". The preview is one
  picture with a name, not a second vault to read out.

## Type

- UI — `Segoe UI Variable Text, Segoe UI`, 11–16px
- Display — `Segoe UI Variable Display, Segoe UI`, 18px and up
- Mono — `Cascadia Mono, Consolas` for passwords, recovery words, PIN

**Cascadia Mono, not Cascadia Code.** Code has programming ligatures, and a ligature in a
password field fuses two characters into one glyph that is not what was typed.

Every window root carries `TextFormattingMode="Display"`, `TextRenderingMode="ClearType"`,
`UseLayoutRounding` and `SnapsToDevicePixels`. WPF defaults to `Ideal`, which is right at 20px+
but leaves 11–13px text visibly soft on a dark background — and softness is most of the
difference between "developer UI" and "product".

**Every window is drawn for 13, and only for 13.** With another `look.font_size`, `TextSize.Apply`
enlarges everything in the window by the same amount, and the window with it, as far as the screen has
room. It changes `Display` to `Ideal` there: `Display` puts every letter on whole pixels for the size it
was drawn at, and enlarged after that it is a blur.

> **Icon glyphs are the one exception.** `Display` mode breaks symbol fonts — MDL2 glyphs come
> out as empty boxes. Icons go in a `TextBlock` using the `Glyph` style, which sets
> `TextFormattingMode="Ideal"`. Never put a glyph in a Button's string `Content`.

## Motion

Seven named entries. Anything not on this list does not animate.

| Name | Duration | Easing | Used for |
|---|---|---|---|
| Tick | 90ms | CubicEase Out | press, glyph swap, a pin seating |
| Shift | 160ms | CubicEase Out | hover, focus ring, selection bar |
| Travel | 240ms | CubicEase InOut | panel change, band state change |
| Settle | 320ms | CubicEase Out | window open |
| Throw | 220ms | CubicEase In | the shear line, once per unlock |
| Breathe | 1100ms | QuadraticEase InOut, forever | the one working pin, nothing else |
| Drain | linear | — | clocks. Easing a timer lies about elapsed time. |

**The first four come from `App.Paint`**, beside the colours, and a style names them: `Duration="{StaticResource
Shift}"`. Never write a number there. For somebody who wants nothing to move all four are 0, and what
was to move is simply there. `App.Still` says who that is: `look.motion = "still"`, or "Animation effects"
switched off in Windows. The pins ask it themselves: they are up or down, and none breathes. Colours may
still change.

**An unlock drawing is the one thing outside this list.** It may hop, spring and go round. In return:

- It has a place of its own, 218 by 150, under the PIN box. It never lies over text or a button.
- It is the only thing that moves. With a drawing there are no pins, and only the line of text under them
  stays.
- Waiting goes round without a jump. The end takes a second at most, and a key or a click ends it at once.
- It is never the only one to say something. The line of text says what is being worked out, and the
  message says that a PIN was wrong.
- It has the colours of the scheme, and no edge: its background is the window's, and the floor in it runs
  out softly at the sides.

The four pins stay what everybody has without asking. How a drawing is played is in
[DESIGN.md](DESIGN.md#the-unlock-drawings), and how one is made in
[DEVELOPING.md](DEVELOPING.md#the-unlock-drawings).

## Done so far

- [x] The token system, and control templates for Button, TextBox and PasswordBox — radius 3,
      a 1px top bevel so raised controls catch light from above, real hover colour animation,
      a pressed state that puts the light out and moves 1px down
- [x] Type and icon pass
- [x] Selection is grey plus a brass bar, not a blue wash
- [x] Brass taken off "Add credential" — adding is not committing
- [x] **The state band** — one control on the unlock and vault windows. Carries the glyph, a
      state line, a detail line and a trailing slot, and is the only thing in the product that
      changes background colour. It replaced both the unlock pill and the grey bottom line.
- [x] **The auto-lock countdown.** The vault used to lock after 5 minutes with no warning at
      all, and the idle timer only ticked every 20 seconds. It now ticks every second and
      reads *"locks in 4:12"*, going brass in the last minute.
- [x] **The unlock second.** A four-pin lock. Each pin seats on something that genuinely
      happened; during Argon2 one pin breathes ±2px. Using the 12 words leaves the second pin
      up on purpose — your phrase does not use this PC's chip, so it would be a lie to seat it.
- [x] **Delete confirms in the footer**, cross-fading in place, backing out after 8 seconds of
      no answer. Replaces a light-grey Win32 MessageBox in the middle of a dark product.
- [x] **Site marks.** A real brand logo where we have one (46 bundled), a generated letter
      mark where we do not, so every row is scannable by shape. The detail panel got a proper
      header — the credential's name is now edited in place as its heading rather than sitting
      in a labelled box below a duplicate of itself.
- [x] **Message lifetimes.** A success clears itself after 4 seconds; anything you must act on
      stays until you act; no timer ever clears an error.
- [x] **The 12 words, read aloud.** A screen reader announces each word in the lists as
      *"Word 1 of 12: half"*. Shown as plain anonymous objects, it read out
      *"{ Number = 1, Word = half }"* (checked with UI Automation, which Narrator and NVDA use).
- [x] **Scroll bars** — a thin thumb in the disabled grey, brighter under the mouse, no arrows and no
      track. Windows' own are white, and beside a long list one of them was the brightest thing in a
      dark window. Only the drawing is ours: the wheel, the keys, dragging and a click above or below
      the thumb are WPF's. The thumb is never shorter than 30px, however long the list.
- [x] **Tooltips, the right-click menu, and a ring round the button the keyboard is on.** Windows
      draws them for a light window: a tooltip was near-white on white, and round the button there was
      a black dotted line on black.
- [x] **The crest** — the vault's own small shield, at the end of the state band. Its colours are its own and the
      same in every scheme, like a site mark's: it says *which* vault this is, never what state it is in. It
      does not move, and nothing happens when it is pressed. A screen reader and the tooltip say it in words.
      [DESIGN.md](DESIGN.md#the-crest) has how it is worked out.
- [x] **Colour schemes** — see above.
- [x] **The settings screen, and a new look without a restart** — see above. The vault window keeps its
      vault, the search, its place in the list and the countdown.
- [x] **Text size**, and **compact rows**: three pixels above and below a row instead of nine, so eleven
      rows fit where there were nine.
- [x] **Unlock drawings, and an app that keeps still for whoever wants that** — see [Motion](#motion).

## Site icons, and why they are bundled

Brand artwork comes from [Simple Icons](https://simpleicons.org), whose files are CC0. The
logos stay their owners' trademarks and are used only to identify those services.

**They are never fetched.** Asking the internet for a favicon — from Google's favicon service
or from each site directly — would tell someone every service you hold a password for, one
request at a time. That is your vault's contents leaking out in plain sight. Bundling costs
about 40KB of path data, works offline and instantly, and leaks nothing.

Anything without bundled artwork still gets a mark: the first letter on a hue derived from a
hash of the name, so the same site always looks the same. Saturation and lightness are fixed —
one lightness for dark schemes, a darker one for light — so only the hue moves, and the marks are
tellable apart without any one shouting. In a scheme whose accent is a grey, as in `mono`, the
letters are grey too.

A logo that would vanish on its tile (under 1.7:1) is painted like the text instead. On a dark
tile those are the black ones — GitHub, Apple, X, Steam — and two very dark blues, PayPal and
Samsung. On a light tile they are the white ones and Snapchat's yellow. Every other brand keeps
its own colour on both.

## Still to do

1. **Pin the unlock body to a fixed height.** The busy panel is now top-aligned like the rest,
   so it no longer leaps down the window — but the panels are still different heights, so the
   content below shifts between steps. Measure the tallest at load rather than hard-coding a
   number, which would clip the 12-word grid at 150% text scaling.
2. **The recovery window** has not had the band or the new footer treatment yet.
3. **Window open.** Root grid fading in over Settle with a 10px lift, started on
   `ContentRendered` rather than `Loaded` so the first frame is already composed. Never animate
   `Window.Opacity` — Win32 promotes it to a layered window, which flickers and degrades text.
4. **The check boxes** still have Windows' own colours, a white box, in every look. So has the list of
   sticks in the recovery window, but only in the default look: its picked row is a pale blue.
