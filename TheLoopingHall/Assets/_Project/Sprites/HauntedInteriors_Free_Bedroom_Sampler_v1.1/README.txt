HAUNTED INTERIORS - FREE BEDROOM SAMPLER v1.1
Pixel art for top-down horror games

START HERE
Use 16x16/ for native PNGs. For Godot or Unity, start with engine_imports/ and
read the included kit's README. For RPG Maker MZ, read docs/MZ_IMPORT_NOTES.txt.
Use nearest-neighbor filtering, integer pixel positions, no mipmaps and no
automatic canvas trimming. Tile grid is 16x16; player frames are 16x32.

WHAT IS INCLUDED
One bedroom theme, with normal and disturbed example arrangements.
10 prop types with 15 individual state sprites:
  Single bed: made/unmade, 16x32
  Nightstand: 16x16
  Table lamp: on/off, 16x32
  Wardrobe: closed/open, 32x32
  Desk: 32x32
  Chair: 16x16
  CRT TV: off/static, 16x16 (static states, not an animated TV clip)
  Oval mirror: normal/cracked, 16x32
  Teddy bear: 16x16
  Rug: 48x32
Eight seamless 16x16 wood floor tiles: four clean and four worn.
Wallpaper walls: intact/damaged, 12 front pieces; 20 semantic caps and 47 wall-top
autotile shapes. One wood door: closed/open/broken plus opening/closing clips.
One 32x32 window: day/night/boarded. Four 64x64 flashlight cones with anchors.
One player with four-direction idle, walk, run and interact, with and without a
flashlight: 32 clips, 120 individual frames, 32 strips and 8 direction sheets.
With the 2 door clips, this sampler has 34 animation clips in total.

PLACEMENT AND PLAYBACK
Direction rows: Down, Left, Right, Up. Strips run left-to-right, with no spacing
or padding. Player bottom-center pivot is (8,32); visible feet touch row 31.
Idle: 2 frames at 2fps, looping. Walk: 4 frames at 8fps, looping, ordered
stand/step-left/stand/step-right. Run: 6 frames at 12fps, looping.
Interact: 3 frames at 10fps, once, then return to the matching idle.
Door opening/closing: 4 frames each at 10fps, once; retain the final door state.
Exact timings, frame files and loop flags are in metadata/player_animations.json
and metadata/door_animations.json. PNGs do not encode playback speed.
GIF previews use rounded 10ms ticks; APNG references preserve exact timing.

Props use bottom-center pivots (width/2,height). Raise wall/tabletop objects to
their mounting surface and put floor decoration such as the rug below actors.
Pivots are placement aids, not collision masks. Wall faces use an upper and lower
tile to make a 32px face; place wall-top caps above the face. Atlas rectangles
are in metadata/tilesheets.json. Autotile masks are in metadata/autotiles.json:
neighbor bits N,NE,E,SE,S,SW,W,NW; ignore a diagonal unless both adjoining
cardinal neighbors are present. Engine-kit terrain connections are not assigned.
Flashlight top-left = player top-left + lens pixel - beam anchor.
See metadata/flashlight_attachment.json; multiply positions/anchors by 3 for MZ.

FILES AND EXAMPLES
16x16/                         Native assets and compact tilesheets
48x48_RPGMakerMZ/scaled_native/ Exact 3x copies of native assets
48x48_RPGMakerMZ/tilesets/      Seven bedroom-only MZ tileset layouts
48x48_RPGMakerMZ/characters/    Four MZ player held-idle/movement layouts
engine_imports/                Godot ZIP and Unity .unitypackage
previews/native/               1x bedrooms, animation previews and contact sheets
previews/4x/                   Enlarged animation previews
previews/tests/                5x5 floor repeats and wall assembly examples
metadata/                      Timings, pivots, atlas regions and room recipes
store_imagery/                 Sampler cover and screenshots
palette/                       Matching 32-color PNG and HEX palette

Open previews/native/hi_sampler_native_review.png for the content overview.
Bedroom scenes are 256x192 at 1x; the walking preview is a 4-second loop.
Room placements are in metadata/scene_assemblies.json. State swaps in previews
use existing sprites; preview text and backgrounds are presentation material.
286 native game PNGs, 286 exact 3x copies and 11 MZ layouts = 583 game PNG
exports. Individual frames, strips, atlases and scales do not add new objects.
FILE_LIST.csv lists image files, dimensions and hashes. contents_manifest.json
lists current contents; FILE_CHECKSUMS.sha256 checks all files except itself.

ENGINE KITS AND LIMITS
Godot and Unity kits include player/door animations, tile resources, prop scenes
or prefabs and an editable bedroom sample. Controls: WASD/arrows move, Shift run,
F flashlight, E interact pose. Read the kit's README before importing.
Tested on Windows in Godot 4.7.2 (Compatibility renderer) and Unity 6000.2.8f1
(built-in renderer, Gamma). Other versions/platforms, URP/HDRP and standalone
builds were not tested. Set your own interaction behavior, AI, UI/inventory
logic and lighting occlusion. Furniture collision shapes are simple and editable.
MZ layouts passed structural/pixel checks; live MZ editor import/playtesting is
unperformed. Stock sheets use three-column movement and held idle; full run,
interact, animated idle and flashlight rendering require suitable integration.
The sampler contains no NPCs, creatures, hospital, school or forest assets.
Fonts and layered source files are not included. Art uses binary alpha (0/255)
and the supplied Survival Horror 32 palette.

LICENSE AND CREDITS
Read LICENSE.txt. Commercial/non-commercial game and media use and modification
are allowed; standalone asset redistribution/resale is prohibited. Credit to
DaddyDarko is appreciated, not required. Assets were created with AI assistance
and iterative pixel, animation and file review.
Palette: Survival Horror 32 by ShatteredReality.
https://lospec.com/palette-list/survival-horror-32

MORE HORROR ASSETS
The full Haunted Interiors pack includes four locations, 150 prop types,
seven characters, 149 animation clips, weather/lighting effects and UI art.
https://dadddydarko.itch.io/haunted-interiors
