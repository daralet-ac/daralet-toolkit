"""Draws the map as it looks in a season, from that season's portal dat and the usual map (Resources/dereth-map.png).

    pip install numpy pillow
    python draw_season.py <season's client_portal.dat> <client_cell_1.dat> <out.png>

    python draw_season.py client_portal_WinterFull.dat client_cell_1.dat ../../src/DaraletPlayer/Resources/dereth-map-winter-full.png

The game changes the season in the portal dat, two ways, and this draws both:
- the region file (0x13000000) gives each terrain type another type's ground texture (winter gives Grassland the Snow
  one), so that ground takes the other type's colour here;
- the trees' textures change (TREES below). Where the game puts those trees is worked out as it does, from the region's
  scenes, and each 24 m cell with some is tinted their colour.

The usual map is Daralet Admin's tools/MapGen drawing, edited by hand (islands painted out, the lands nobody has been to
darkened, lettering). So each pixel is compared with what MapGen draws there: one that's the same, or only darkened, is
drawn again in the season's colours and darkened as much; anything else (the lettering, painted-out sea) is kept. If
the usual map is edited, run this again for each season.

--guess-full-winter: for want of the full winter's own dat, snow on more ground than the dat given says (GUESSED_SNOW).
"""
import argparse
import io
import mmap
import os
import struct

import numpy as np
from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))
USUAL_MAP = os.path.join(HERE, "..", "..", "src", "DaraletPlayer", "Resources", "dereth-map.png")

CELLS = 2040   # 255 landblocks of 8 cells
SIZE = 2048
MARGIN = (SIZE - CELLS) // 2
REGION = 0x13000000

# by terrain type: MapGen's colour, and the ground texture (0x05) the type has out of season
TERRAIN = [
    ("BarrenRock", (118, 108, 96), 0x0500145C), ("Grassland", (98, 132, 62), 0x05001459),
    ("Ice", (214, 230, 238), 0x05001468), ("LushGrass", (74, 126, 48), 0x05002F6F),
    ("MarshSparseSwamp", (86, 102, 64), 0x05001467), ("MudRichDirt", (108, 88, 62), 0x05001462),
    ("ObsidianPlain", (52, 46, 52), 0x05001463), ("PackedDirt", (134, 114, 82), 0x05001465),
    ("PatchyDirt", (128, 116, 80), 0x0500145B), ("PatchyGrassland", (112, 132, 72), 0x05001457),
    ("SandYellow", (206, 186, 132), 0x0500145D), ("SandGrey", (164, 158, 142), 0x0500145F),
    ("SandRockStrewn", (172, 156, 120), 0x0500145E), ("SedimentaryRock", (142, 122, 100), 0x050014A7),
    ("SemiBarrenRock", (128, 118, 96), 0x0500145A), ("Snow", (240, 242, 246), 0x05001464),
    ("WaterRunning", (62, 112, 170), 0x0500146A), ("WaterStandingFresh", (60, 106, 160), 0x05001461),
    ("WaterShallowSea", (56, 102, 166), 0x0500146C), ("WaterShallowStillSea", (52, 96, 160), 0x05001469),
    ("WaterDeepSea", (32, 62, 122), 0x0500146B), ("ForestFloor", (62, 92, 42), 0x05001466),
    ("FauxWaterRunning", (62, 112, 170), 0x0500146A), ("SeaSlime", (72, 112, 92), 0x05001827),
    ("Argila", (162, 112, 72), 0x0500145C), ("Volcano1", (92, 42, 32), 0x0500181F),
    ("Volcano2", (112, 52, 32), 0x05001924), ("BlueIce", (152, 190, 230), 0x05001900),
    ("Moss", (82, 116, 56), 0x05001C3A), ("DarkMoss", (56, 82, 42), 0x05001C3B),
    ("Olthoi", (122, 102, 62), 0x05001C3C), ("DesolateLands", (102, 92, 82), 0x0500145C),
]
NAMES = [name for name, _, _ in TERRAIN]
ROAD = (150, 130, 95)
WATER = [16, 17, 18, 19, 20, 22]

# ground under a season's snow or ice, a little greyer than what's there all year, so the ice fields still stand out
SEASON_SNOW = {0x05001464: (212, 219, 229), 0x05001468: (190, 205, 217)}

# the trees' textures that change with the season, one of each tree's (its leaves)
TREES = [0x050025F3, 0x050025FE, 0x05002600, 0x05002608, 0x0500260A, 0x05002B8B, 0x05002B8C, 0x05002B90]
TREE_TINT = 0.62      # how far a cell with one such tree goes to its colour...
MORE_TREES = 0.12     # ...and how much further for each one more
TREE_BRIGHTNESS = 1.95  # a texture's average is dull beside the map's flat colours

GUESSED_SNOW = {"LushGrass": 0x05001464, "ForestFloor": 0x05001464, "Moss": 0x05001464, "DarkMoss": 0x05001464,
                "SemiBarrenRock": 0x05001468, "PatchyDirt": 0x05001468, "MarshSparseSwamp": 0x05001468}


def u32(data, at):
    return struct.unpack_from("<I", data, at)[0]


class Dat:
    """A game dat file: its directory (a B-tree) read once, files read by id."""

    def __init__(self, path):
        self.file = open(path, "rb")
        self.data = mmap.mmap(self.file.fileno(), 0, access=mmap.ACCESS_READ)
        self.block = u32(self.data, 0x144)
        self.files = {}
        nodes = [u32(self.data, 0x160)]

        while nodes:
            node = self.blocks(nodes.pop(), 62 * 4 + 4 + 61 * 24)
            count = u32(node, 248)

            for i in range(count):
                _, file_id, at, size = struct.unpack_from("<4I", node, 252 + i * 24)
                self.files[file_id] = (at, size)

            if u32(node, 0):
                nodes += struct.unpack_from("<%dI" % (count + 1), node, 0)

    def blocks(self, at, size):
        out = bytearray()

        while at and len(out) < size:
            out += self.data[at + 4:at + 4 + min(self.block - 4, size - len(out))]
            at = u32(self.data, at)

        return bytes(out)

    def __getitem__(self, file_id):
        return self.blocks(*self.files[file_id])


class Region:
    """The parts of the region file the map needs."""

    def __init__(self, dat):
        data = dat[REGION]
        name = struct.unpack_from("<H", data, 12)[0]
        defs = 12 + (2 + name + 3) // 4 * 4
        self.heights = np.frombuffer(data, "<f4", 256, defs + 32)

        # the sky and sounds before them are long to read through, so the rest is found by what it looks like
        start = data.find(b"BarrenRock") - 6

        if start < 0 or u32(data, start) != 32:
            raise SystemExit("Couldn't find the terrain types in the region file")

        at = start + 4
        self.scene_types = []

        for _ in range(32):
            at = at + (2 + struct.unpack_from("<H", data, at)[0] + 3) // 4 * 4
            count = u32(data, at + 4)
            self.scene_types.append(struct.unpack_from("<%dI" % count, data, at + 8))
            at += 8 + 4 * count

        self.textures = self.read_textures(data, at)
        self.scenes = self.read_scenes(data, start)

    @staticmethod
    def read_textures(data, at):
        """Each terrain type's ground texture: 44-byte entries of the type, the texture and 9 more numbers."""
        for start in range(at, len(data) - 32 * 44, 4):
            if all(u32(data, start + i * 44) == i and u32(data, start + i * 44 + 4) >> 24 == 5 for i in range(32)):
                return [u32(data, start + i * 44 + 4) for i in range(32)]

        raise SystemExit("Couldn't find the ground textures in the region file")

    @staticmethod
    def read_scenes(data, end):
        """The scenes of each scene type: the list that ends just where the terrain types start."""
        for start in range(end - 4, 0, -4):
            count = u32(data, start)

            if not 20 < count < 400:
                continue

            at, found = start + 4, []

            while len(found) < count and at + 8 <= end:
                scenes = u32(data, at + 4)

                if at + 8 + 4 * scenes > end:
                    break

                ids = struct.unpack_from("<%dI" % scenes, data, at + 8)

                if any(i >> 24 != 0x12 for i in ids):
                    break

                found.append(ids)
                at += 8 + 4 * scenes

            if len(found) == count and at == end:
                return found

        raise SystemExit("Couldn't find the scenes in the region file")


def read_landscape(cell):
    """The terrain and height at every landscape vertex, [east, north]."""
    terrain = np.zeros((CELLS + 1, CELLS + 1), np.uint16)
    height = np.zeros((CELLS + 1, CELLS + 1), np.uint8)

    for x in range(255):
        for y in range(255):
            block = (x << 24) | (y << 16) | 0xFFFF

            if block in cell.files:
                data = cell[block]
                area = np.s_[x * 8:x * 8 + 9, y * 8:y * 8 + 9]
                terrain[area] = np.frombuffer(data, "<u2", 81, 8).reshape(9, 9)
                height[area] = np.frombuffer(data, np.uint8, 81, 8 + 162).reshape(9, 9)

    return terrain, height


class Trees:
    """Where the season's trees are and what colour."""

    def __init__(self, portal, region):
        self.portal, self.region = portal, region
        self.known = {}

    def textures(self, object_id):
        """Every texture an object (a setup, 0x02, or a model, 0x01) is drawn with."""
        if object_id not in self.known:
            found = set()

            if object_id in self.portal.files:
                data = self.portal[object_id]

                if object_id >> 24 == 2:
                    for part in struct.unpack_from("<%dI" % u32(data, 8), data, 12):
                        found |= self.textures(part)
                elif object_id >> 24 == 1:
                    count, at = (data[8], 9) if data[8] < 0x80 else (((data[8] & 0x7F) << 8) | data[9], 10)

                    for surface_id in struct.unpack_from("<%dI" % count, data, at):
                        surface = self.portal[surface_id]

                        if u32(surface, 0) & 6:  # drawn with a picture, not a plain colour
                            found.add(u32(surface, 4))

            self.known[object_id] = found

        return self.known[object_id]

    def colour(self, texture):
        """The average of what's solid in a texture's picture, or None if next to nothing is (a bare tree)."""
        picture = self.portal[u32(self.portal[texture], 13)]
        width, height, kind, length = struct.unpack_from("<4I", picture, 8)
        data = picture[24:24 + length]

        if kind == 21:
            image = np.frombuffer(data, np.uint8).reshape(height, width, 4)[:, :, [2, 1, 0, 3]]
        elif kind in (0x31545844, 0x33545844, 0x35545844):  # DXT1, 3 and 5: PIL reads them with a DDS header on
            header = (b"DDS " + struct.pack("<7I", 124, 0x1007, height, width, 0, 0, 1) + bytes(44)
                      + struct.pack("<10I", 32, 4, kind, 0, 0, 0, 0, 0, 0x1000, 0) + bytes(12))
            image = np.asarray(Image.open(io.BytesIO(header + data)).convert("RGBA"))
        else:
            raise SystemExit("0x%08X's picture is of a kind this doesn't read (%d)" % (texture, kind))

        solid = image[..., 3] > 128
        return image[solid][:, :3].mean(0) if solid.mean() > 0.2 else None

    def tint(self, terrain):
        """The trees' colour and how strongly to use it, for each cell. The sums are the game's own
        (LandblockStruct.get_land_scenes in daralet-ACE), but for steep slopes and buildings, which keep some away."""
        types, scenes = (terrain >> 2) & 31, terrain >> 11
        x, y = np.meshgrid(np.arange(CELLS, dtype=np.uint32), np.arange(CELLS, dtype=np.uint32), indexing="ij")
        number = lambda value: np.uint32(value & 0xFFFFFFFF)
        unit = 2.3283064e-10

        pick = (y * (number(712977289) * x + number(1813693831)) - number(1109124029) * x + number(2139937281)) * unit
        chance = number(-1109124029) * x + number(1813693831) * y
        step = number(1360117743) * x * y + number(1888038839)
        chosen = np.zeros((CELLS, CELLS), np.uint32)

        for kind, options in enumerate(self.region.scene_types):
            for index, scene_type in enumerate(options):
                here = (types == kind) & (scenes == index)
                ids = self.region.scenes[scene_type]

                if ids and here.any():
                    chosen[here] = np.array(ids, np.uint32)[(len(ids) * pick[here]).astype(int) % len(ids)]

        count = np.zeros((CELLS, CELLS))
        total = np.zeros((CELLS, CELLS, 3))
        colours = {texture: self.colour(texture) for texture in TREES}

        for scene_id in np.unique(chosen):
            if not scene_id:
                continue

            here = chosen == scene_id
            scene = self.portal[int(scene_id)]

            for i in range(u32(scene, 4)):
                at = 8 + i * 76
                leaves = [colours[t] for t in self.textures(u32(scene, at)) if colours.get(t) is not None]

                if not leaves or u32(scene, at + 72):
                    continue

                grows = (chance[here] - step[here] * number(23399 + i)) * unit < struct.unpack_from("<f", scene, at + 32)[0]
                count[here] += grows
                total[here] += grows[:, None] * np.mean(leaves, 0)

        colour = np.clip(total / np.maximum(count, 1)[..., None] * TREE_BRIGHTNESS, 0, 255)
        return colour, np.where(count > 0, np.minimum(TREE_TINT + MORE_TREES * (count - 1), 0.9), 0)


def draw(terrain, slope, colours, trees=None):
    """The map as MapGen draws it, as an image's rows and columns."""
    types = (terrain >> 2) & 31
    water = np.isin(types, WATER)
    road = ((terrain & 3) != 0) & ~water
    ground = np.array(colours, float)[types]

    if trees is not None:
        tint, strength = trees
        strength = np.where(water, 0, strength)[..., None]
        ground = ground * (1 - strength) + tint * strength

    ground[road] = ROAD
    ground = np.clip(ground * np.where(water, 1, slope)[..., None], 0, 255)
    image = np.empty((SIZE, SIZE, 3))
    image[:] = colours[NAMES.index("WaterDeepSea")]
    image[MARGIN:MARGIN + CELLS, MARGIN:MARGIN + CELLS] = np.floor(ground).transpose(1, 0, 2)[::-1]
    return image


def main():
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("portal", help="the season's client_portal.dat")
    parser.add_argument("cell", help="client_cell_1.dat")
    parser.add_argument("output", help="the PNG to write")
    parser.add_argument("--usual", default=USUAL_MAP, help="the usual map (default: the plugin's)")
    parser.add_argument("--guess-full-winter", action="store_true", help="snow on more ground than the dat says")
    options = parser.parse_args()

    portal = Dat(options.portal)
    region = Region(portal)
    vertices, height = read_landscape(Dat(options.cell))
    height = region.heights[height]
    terrain = vertices[:-1, :-1].astype(int)
    east = height[1:, :-1] - height[:-1, :-1]
    north = height[:-1, 1:] - height[:-1, :-1]
    slope = np.clip(1 + (north - east) * 0.012, 0.55, 1.35)

    usual_colours = [colour for _, colour, _ in TERRAIN]
    by_texture = {texture: colour for _, colour, texture in reversed(TERRAIN)}
    colours = []

    for i, (name, colour, usual) in enumerate(TERRAIN):
        texture = region.textures[i]

        if options.guess_full_winter and texture == usual:
            texture = GUESSED_SNOW.get(name, texture)

        if texture != usual:
            if texture not in SEASON_SNOW and texture not in by_texture:
                raise SystemExit("%s has a ground texture this doesn't know, 0x%08X" % (name, texture))

            colour = SEASON_SNOW.get(texture) or by_texture[texture]
            print("%s is drawn as 0x%08X, %s" % (name, texture, colour))

        colours.append(colour)

    usual = np.asarray(Image.open(options.usual).convert("RGB")).astype(float)

    if usual.shape != (SIZE, SIZE, 3):
        raise SystemExit("The usual map isn't %dx%d" % (SIZE, SIZE))

    plain = draw(terrain, slope, usual_colours)
    season = draw(terrain, slope, colours, Trees(portal, region).tint(terrain))

    # how much darker than MapGen's the usual map is at each pixel, and whether darker is all it is
    darker = (usual * plain).sum(-1) / np.maximum((plain * plain).sum(-1), 1)
    same = (np.abs(usual - plain * darker[..., None]).max(-1) <= 2.5) & (darker < 1.03)
    image = np.where(same[..., None], season * darker[..., None], usual)
    print("%.1f%% of the map is MapGen's, %.1f%% of it drawn differently" % (
        100 * same.mean(), 100 * (np.abs(image - usual).max(-1) > 3).mean()))

    Image.fromarray(np.clip(image + 0.5, 0, 255).astype(np.uint8)).save(options.output, optimize=True)
    print("Wrote %s (%d KB)" % (options.output, os.path.getsize(options.output) // 1024))


if __name__ == "__main__":
    main()
