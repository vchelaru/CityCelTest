# What the user decided about the look

## Cars

The user approved this style on 2026-12-30. The small car (`car` in `art/kit.py`) is the example that every other car matches.

- **A slightly thicker line around a car, against what is behind it, and much finer lines on it.** Strong lines inside made the cars look elementary. Both widths are at the top of `Content/Cel.fx`: `CarContour` and `CarInside`.
- **Every part is real geometry.** Windows sit in slightly, doors have a cut seam, lamps, plate and handles are parts of their own.
- **Every kind of part has one solid color.** Nothing is painted on to look like a line or a detail, because painted lines next to drawn ones look bad. Only signs and stripes are flat, and they have no lines.
- **Our cars don't have to match the cars in the artist's own game.** The artist's pictures show how to build models and materials, and our look stays the one above.

## Shadows

- **Every shadow has a crisp edge, at any distance.** Real shadows get blurry far from what casts them, but a blurry one doesn't fit the hard color steps of this style, and our large sun would make the blur huge.
- **A shadow from far away gets a simpler outline instead.** It loses small bumps and jagged bits. If clouds throw shade one day, it is in big rounded patches with clean edges.
- **The ground is lit while any part of the sun shows over a mountain.** Half a sun in the sky above a road in full shade looked wrong.

## Sun beams

- **Beams that lie nearly flat look good, and steep ones do not.** They belong to a sun at the side of the view.
- **A beam that rotates while the camera turns looks weird**, even though the sun's angle explains it.
- **With the sun in view, two flat glow rings around it replace the beams.** The user approved this from the mock video `beams-turn-mock.mp4` in `pictures/`.

## Light when leaving a tunnel

Not now. The user wants an HDR look: light that is really brighter than the rest of the scene, so that eyes have to get used to it. Three mocks were turned down (videos `tunnel-exit-*` in `pictures/`):

- **Only the outside washed out, the car not:** too washed out, and the car looked untouched.
- **The whole picture mixed with white:** looks like fog, because dark lines turn gray.
- **The whole picture brighter:** still a filter over the screen, which is not what the user wants.

Before another try, find out with the user which games or pictures have the HDR look they mean. It probably needs brightness above white in the renderer, which is work for the coder, and not a mock on finished frames.
