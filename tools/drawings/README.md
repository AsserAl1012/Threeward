# The unlock drawings

`scenes` has the eight drawings as they were made: pictures in SVG that CSS moves. The apps cannot play
that. They play Lottie files, the ones in `src/PassVault.Core/Resources/drawings`, and `bake.mjs` makes
those from the scenes:

```bash
node tools/drawings/bake.mjs            # all of them, in about half a minute
node tools/drawings/bake.mjs cat dog    # only these
```

It needs Windows with Edge, which runs without a window, and Node 22 or newer. There are no packages to
install. The same scene always gives the same file, so git shows a change only in what you changed.

## Change one, or make a new one

1. Open a scene in a browser. The three buttons under it show its three parts. A new drawing starts as a
   copy of a scene. The name of the file is what people will write in `config.toml`.
2. Draw. This has to be so:
   - The picture is `viewBox="0 0 320 220"`, and its first shape is the background and fills all of it.
   - `wait`, `open` and `fail` are the classes `s-wait`, `s-open` and `s-fail` on the `<svg>`. `wait` goes
     round and round. Its first moment is also the picture that stands still beside the PIN box, so nothing
     may hang crooked in it: a delay of minus half a swing starts a swing in its middle. `open` and `fail`
     play once, from that picture on. `open` stays at its last pose, and `fail` has to be back at that
     picture when it ends, or the drawing jumps. What they do after one second is cut off.
   - Seventeen colours change with the colour scheme. The list is in
     `src/PassVault.Core/Config/UnlockDrawing.cs`, with what each of them becomes. `#0E0F12` is the window
     behind the drawing, `#D8A249` the brass, `#E8EAED` the text, `#EC6A60` the red.
   - What must keep its colour — fur, a flame, gold on a red envelope — gets one that is not on that list.
     One step beside it is enough: `#0E0F13` for the black of an eye.
   - A shadow is black and see-through, `fill="#000000" opacity=".35"`. Then it is right on a light floor too.
3. Run `bake.mjs` with its name. More than 60,000 bytes is a lot for one drawing.
4. For a new one, do what [DEVELOPING.md](../../DEVELOPING.md#the-unlock-drawings) says under "The unlock
   drawings": the apps have to know its name.
5. Look at it on the settings screen of both apps, beside the scene in the browser, and in a light scheme.

## What it can do

Paths, circles, ellipses, rectangles, polygons, groups, `<use>`, dashes, mirrored parts, CSS animations and
transitions, and paths that change their shape.

Colour gradients, half see-through colours (`rgba`; use `opacity`), `<line>`, `<polyline>` and text stop it
with a message. Clip paths, masks and filters are left out without one.

## How it works

- `bake.mjs` gives Edge a page with the scenes in it, and gets a Lottie file back from each.
- `page.js` runs behind every scene. It stops the clock at each of 60 frames a second and notes for every
  shape where it is, how it is turned and squeezed, its colours, its lines and how see-through it is. It
  keeps a moment only where a straight line between its neighbours would be off by something you can see.
- The parts of `wait` can have different rhythms, and it has to begin again without a jump. So it gets a
  length between 2 and 6 seconds, and each rhythm is made a little faster or slower until all of them fit.
- Three things about Skottie, which plays the files, if you ever change one by hand. It does not know the
  even-odd fill rule, so a hole is cut out with a merge. Two keys at the same time go wrong, so a jump is
  two keys a hundredth of a frame apart. And it needs no easing handles where something moves evenly, so
  they are left out. Some other players insist on them.
