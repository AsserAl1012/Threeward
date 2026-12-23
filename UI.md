# How Threeward looks

Dark graphite, hairline edges, and one brass colour that appears **only** where something is
live or where something commits. Nothing else on a Windows desktop looks quite like it, and
almost all of it lives in two files in `src/PassVault.App`: the colours in `App.xaml`, and
everything made from them in `Styles.xaml`.

That is the default look. `look.scheme` swaps the colours and nothing else — see
[Colour schemes](#colour-schemes).

Threeward was called PassVault until version 1.0.2. The code keeps that name — namespaces,
project folders (`src/PassVault.App` and the rest) and the brand files — so the paths here are
right as they are.

## Which app this is about

This file is the **Windows app** (`src/PassVault.App`, WPF). Everything below is about it.

The **Linux window app** (`src/PassVault.Linux`, Avalonia) does not have this look. It is
plain Avalonia with its Fluent 2 theme: light or dark as the desktop is (or as `look.theme`
says), text at `look.font_size`, and one window — the unlock screen, then the vault, then the
unlock screen again on lock. Only with a `look.scheme` does it take its colours from the same
place as the Windows app. Every box and button there has a spoken name for screen readers.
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
exceeds 10px. Text is never scaled — WPF scaled text goes blurry.

**Colours are declared as `<Color>` first, brushes derived from them.** A brush handed out by
StaticResource is shared and frozen; animating it throws *"Cannot animate on an immutable object
instance"*. Templates that animate a colour mint their own brush from the Color.

**Nothing but colours goes in `App.xaml`.** A style takes its colours once, as it is read, and keeps
them. So `App.Paint` puts the scheme's colours in place first and only then loads `Styles.xaml`. It
was tried the other way round, with colour and styles in one file: the band and the pins followed
the scheme, while Save, the picked row and every background stayed as they were. A test fails if a
style or a brush finds its way back into `App.xaml`.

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
| Active | `#23272E` | hover, selected row |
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

The table above is the default look, and `App.xaml` is where it lives. Every other `look.scheme` is
worked out in `src/PassVault.Core/Config/Look.cs`, which both window apps use. The names and what
they look like are in [MANUAL.md](MANUAL.md#colours).

**A scheme is five colours** — background, text, accent, danger, success — in one line of
`Look.Schemes`. One function works out the other seventeen from them, in the same steps the default
look takes from Void towards its text. Three things do not follow the default look:

- **On a light background, panels go towards white**, not towards the text. A step darker looks dirty
  there, not raised.
- **Black with white text gets strong lines** — that is `contrast`. Whoever picks it needs to see
  where a box ends, not only what is in it.
- **A colour of the user's own** (`"#2FA37C"`, `"light #C2456B"`) becomes the accent, with a breath
  of it in the background and the text. If it is itself a red or a green, danger or success moves 35
  degrees round the colour wheel, away from it: a red Save beside a red Delete is asking for the
  wrong click.

**It can be read because the code sees to it, not because somebody looked.** These hold on Void,
Surface, Raised, Active and all four washes of the band:

| | At least |
|---|---|
| Text | 7:1 |
| Secondary text | 4.5:1 |
| Accent, danger, success — they are all used as text | 4.5:1 |
| The label on an accent button, also under the mouse and pressed | 4.5:1 |
| Disabled text — dimmer on purpose, but still there | 2.5:1 |

A colour that falls short is made lighter or darker until it passes, and no further.
`LookTests` checks this for every scheme, for 2,640 colours somebody could type, and for the default
look too.

**To add a scheme**, add its line to `Look.Schemes` and its name to `Settings.Template` and the
manual, run the tests, and then look at it — the tests say it can be read, not that it is beautiful.
`true` in its line makes it free for everybody, as `paper` and `contrast` are. `false` means it comes
with a licence, as a colour of the user's own does. "Eight more colour schemes" then becomes nine: a
test points at `LicenceText.Adds`, and LICENCE.md, the manual and the website say it too.

**The rest that has to follow a scheme**, on Windows: the title bar is dark only when the scheme is.
Logos and letter marks change with the tile behind them (below). And three things Windows draws as if
every window were light: tooltips, the right-click menu of a text box, and the dotted line round
whatever the keyboard is on. With a scheme they take its colours, and a button gets a 2px ring in the
accent instead of the line — outside it, so that it shows round a filled one too.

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
- [x] **Colour schemes** — see above.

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
tellable apart without any one shouting.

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
4. **In the default look, tooltips and the right-click menu cannot be read, and you cannot see which
   button the keyboard is on.** Windows draws the first two pale, and the app-wide `TextBlock` style
   paints their text near-white; the line round the button is black. With a scheme all three are
   fixed. The default look was left alone, because it was to stay exactly as it was. To fix it there
   too, take `if (look is null) return;` out of `App.Paint`.
5. **The stick list in the recovery window and the check boxes** still have Windows' own colours — a
   blue highlight, a white box — in every scheme.
