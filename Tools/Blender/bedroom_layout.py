"""
Single-source-of-truth 10x Bedroom Floorplan & Coordinate Spec for Bedroom Doll Game.

Verified FBX export mapping (axis_forward='-Z', axis_up='Y', bake_space_transform=True):
  Local Blender (xb, yb, zb)  ->  Local Unity (xu, yu, zu) = (-xb, zb, -yb)
  Inverse Unity (xu, yu, zu)  ->  Local Blender (xb, yb, zb) = (-xu, -zu, yu)

Because Blender looking -Y (Right = -X, Up = +Z) and Unity looking +Z (Right = +X, Up = +Y)
are exact non-mirrored visual twins under this mapping:
  - Every modular asset is authored with its functional FRONT facing Blender -Y (= Unity +Z).
  - A Unity scene placement at (ux, uy, uz) with Unity Y-rotation `yaw_deg` (clockwise from +Y)
    maps to Blender Overview placement (-ux, -uz, uy) with Blender Z-rotation `-yaw_deg`.
"""

import math


# Interior room dimensions (10x real-world scale: 1 BU = 1 UU).
ROOM_WIDTH = 40.0        # Unity X in [-20, +20] (West -X, East +X)
ROOM_LENGTH = 50.0       # Unity Z in [-25, +25] (South -Z, North +Z)
ROOM_HEIGHT = 29.0       # Unity Y in [0, 29]
WALL_THICKNESS = 1.6

# East Wall Wardrobe/Closet Alcove (Unity +X = Blender -X)
ALCOVE_Z_MIN = -10.0
ALCOVE_Z_MAX = 10.0
ALCOVE_DEPTH = 3.5       # Extends X from +20.0 to +23.5
ALCOVE_HEIGHT = 23.5

# North Wall Recessed Moonlight Window (Unity +Z = Blender -Y)
WINDOW_X_MIN = -8.5
WINDOW_X_MAX = 8.5
WINDOW_Y_MIN = 5.8       # Deep beveled windowsill at Y = 5.8
WINDOW_Y_MAX = 14.4      # Top casing cleanly beneath CurtainRod at Y = 15.2
WINDOW_RECESS = 1.6

# South Wall Bedroom Door (Unity -Z = Blender +Y)
DOOR_X_MIN = 2.5
DOOR_X_MAX = 11.0        # 8.5u wide
DOOR_HEIGHT = 20.5       # 20.5u tall


def unity_to_blender_pos(u_pos):
    """Map Unity world/local (ux, uy, uz) -> Blender Z-up (xb, yb, zb)."""
    ux, uy, uz = u_pos
    return (-float(ux), -float(uz), float(uy))


def blender_to_unity_pos(b_pos):
    """Map Blender Z-up (xb, yb, zb) -> Unity Y-up (ux, uy, uz)."""
    xb, yb, zb = b_pos
    return (-float(xb), float(zb), -float(yb))


def local_blender_to_world_unity(local_b, prefab_u_pos, prefab_yaw_deg):
    """Compute exact Unity world position of a child point authored in Blender local coords."""
    lx, ly, lz = blender_to_unity_pos(local_b)
    rad = math.radians(prefab_yaw_deg)
    # Unity left-handed +Y rotation: x' = x*cos + z*sin, z' = -x*sin + z*cos
    cos_a = math.cos(rad)
    sin_a = math.sin(rad)
    rx = lx * cos_a + lz * sin_a
    rz = -lx * sin_a + lz * cos_a
    px, py, pz = prefab_u_pos
    return (round(px + rx, 3), round(py + ly, 3), round(pz + rz, 3))


# Exact planned Unity scene placements (used for Blender Overview AND saved to JSON for Phase 3B).
BEDROOM_PLACEMENTS = [
    # --- Architectural Shell ---
    {
        "instance_name": "ENV_RoomShell",
        "asset_name": "ENV_RoomShell",
        "category": "Environment",
        "unity_pos": [0.0, 0.0, 0.0],
        "unity_yaw_deg": 0.0,
        "notes": "40x50x29 interior shell, North moonlight window, South door, East closet alcove, 2 ceiling grapple pendants.",
    },
    # --- Hero Furniture ---
    {
        "instance_name": "ENV_Bed",
        "asset_name": "ENV_Bed",
        "category": "Environment",
        "unity_pos": [-9.5, 0.0, -4.5],
        "unity_yaw_deg": 90.0,
        "notes": "Headboard against West wall (X=-20), facing East (+X). 1.25u under-bed crouch stealth hub + 2 footboard finial grapple anchors.",
    },
    {
        "instance_name": "ENV_Nightstand",
        "asset_name": "ENV_Nightstand",
        "category": "Environment",
        "unity_pos": [-17.2, 0.0, 6.2],
        "unity_yaw_deg": 90.0,
        "notes": "North side of Bed against West wall; lower shelf + ajar drawer form natural climb route to Bed (Y=5.2 -> 5.3).",
    },
    {
        "instance_name": "ENV_Rug",
        "asset_name": "ENV_Rug",
        "category": "Environment",
        "unity_pos": [9.0, 0.0, -5.0],
        "unity_yaw_deg": 0.0,
        "notes": "Walkable beveled rug (0.06u thick, 14.4x13.0) centered cleanly between Bed foot and Wardrobe with zero leg overlap.",
    },
    {
        "instance_name": "ENV_Desk",
        "asset_name": "ENV_Desk",
        "category": "Environment",
        "unity_pos": [-10.4, 0.0, 20.8],
        "unity_yaw_deg": 180.0,
        "notes": "Beneath west side of North moonlight window, facing South (-Z), leaving broad moonlight floor pool. Starting safe hub (top Y=7.5).",
    },
    {
        "instance_name": "ENV_Chair",
        "asset_name": "ENV_Chair",
        "category": "Environment",
        "unity_pos": [-8.8, 0.0, 13.5],
        "unity_yaw_deg": 18.0,
        "notes": "Cleanly clear of Desk front & pulled-out drawer; seat Y=4.1 + armrests Y=5.65 form climb path to Desk top Y=7.5.",
    },
    {
        "instance_name": "ENV_Wardrobe",
        "asset_name": "ENV_Wardrobe",
        "category": "Environment",
        "unity_pos": [19.8, 0.0, 0.5],
        "unity_yaw_deg": -90.0,
        "notes": "Tucked into East alcove (X=+20..+23.5), slightly ajar doors facing West (-X). Top cornice Y=20.0 + upper hook grapple anchor.",
    },
    {
        "instance_name": "ENV_Bookshelf",
        "asset_name": "ENV_Bookshelf",
        "category": "Environment",
        "unity_pos": [-10.5, 0.0, -22.5],
        "unity_yaw_deg": 0.0,
        "notes": "Against South-West wall, facing North (+Z). Staggered grapple high-ground shelves (up to Y=18.8) + 2 bracket grapple anchors.",
    },
    {
        "instance_name": "ENV_CurtainRod",
        "asset_name": "ENV_CurtainRod",
        "category": "Environment",
        "unity_pos": [0.0, 14.65, 24.9],
        "unity_yaw_deg": 180.0,
        "notes": "Mounted cleanly above North window trim (rod Y=15.6); 3 grapple ring anchors at Y=15.03, Z=22.9 spaced 9.2u apart.",
    },
    {
        "instance_name": "ENV_BookStack_Steps_Desk",
        "asset_name": "ENV_BookStack_Steps",
        "category": "Environment",
        "unity_pos": [-4.2, 0.0, 11.4],
        "unity_yaw_deg": -28.0,
        "notes": "3-tier storybook stepping stones (0.32 / 1.05 / 2.10) placed cleanly beside ENV_Chair leading onto seat (4.10).",
    },
    {
        "instance_name": "ENV_BookStack_Steps_Shelf",
        "asset_name": "ENV_BookStack_Steps",
        "category": "Environment",
        "unity_pos": [-2.8, 0.0, -17.2],
        "unity_yaw_deg": 15.0,
        "notes": "Stepping stones bridging floor toward South-West Bookshelf lower tier & Bed.",
    },
    # --- Practical Realtime Lamps ---
    {
        "instance_name": "LIGHT_DeskLamp",
        "asset_name": "LIGHT_DeskLamp",
        "category": "Light",
        "unity_pos": [-15.2, 7.5, 19.6],
        "unity_yaw_deg": 135.0,
        "notes": "Starting LIT warm safe zone on SW/front-west desktop corner (Y=7.5), well clear of back hutch.",
    },
    {
        "instance_name": "LIGHT_NightstandLamp",
        "asset_name": "LIGHT_NightstandLamp",
        "category": "Light",
        "unity_pos": [-17.1, 5.2, 6.2],
        "unity_yaw_deg": 90.0,
        "notes": "Starting OFF switchable bedside lamp on Nightstand top (Y=5.2), near patrol lane.",
    },
    # --- Noisy Physics Hazards ---
    {
        "instance_name": "PROP_Noisy_Can_01",
        "asset_name": "PROP_Noisy_Can",
        "category": "Prop",
        "unity_pos": [3.5, 0.0, 5.2],
        "unity_yaw_deg": 0.0,
        "notes": "Floor noise hazard between Bed foot and Wardrobe lane.",
    },
    {
        "instance_name": "PROP_Noisy_Can_02",
        "asset_name": "PROP_Noisy_Can",
        "category": "Prop",
        "unity_pos": [-2.2, 0.0, -13.8],
        "unity_yaw_deg": 35.0,
        "notes": "Floor noise hazard along South side of Bed.",
    },
    {
        "instance_name": "PROP_Noisy_WoodBlock_01",
        "asset_name": "PROP_Noisy_WoodBlock",
        "category": "Prop",
        "unity_pos": [3.6, 0.0, -13.2],
        "unity_yaw_deg": 28.0,
        "notes": "Child's toy block cleanly on wood floor south of rug & along patrol path.",
    },
    {
        "instance_name": "PROP_Noisy_WoodBlock_02",
        "asset_name": "PROP_Noisy_WoodBlock",
        "category": "Prop",
        "unity_pos": [0.8, 0.0, 10.6],
        "unity_yaw_deg": -16.0,
        "notes": "Child's toy block near Desk approach.",
    },
    {
        "instance_name": "PROP_Noisy_Marble_01",
        "asset_name": "PROP_Noisy_Marble",
        "category": "Prop",
        "unity_pos": [8.4, 0.0, 3.8],
        "unity_yaw_deg": 0.0,
        "notes": "Rolling glass marble near Wardrobe approach.",
    },
    {
        "instance_name": "PROP_Noisy_Marble_02",
        "asset_name": "PROP_Noisy_Marble",
        "category": "Prop",
        "unity_pos": [2.8, 0.065, -4.5],
        "unity_yaw_deg": 0.0,
        "notes": "Rolling glass marble resting cleanly on top of ENV_Rug outside Bed stealth exit.",
    },
    # --- Placeholder Collectible Pickups ---
    {
        "instance_name": "ITEM_Battery_LowRisk",
        "asset_name": "ITEM_BatteryPlaceholder",
        "category": "Item",
        "unity_pos": [12.5, 0.0, -15.5],
        "unity_yaw_deg": 0.0,
        "notes": "Risky low-ground pickup in SE shadow patrol zone.",
    },
    {
        "instance_name": "ITEM_Battery_HighShelf",
        "asset_name": "ITEM_BatteryPlaceholder",
        "category": "Item",
        "unity_pos": [-10.5, 13.0, -21.8],
        "unity_yaw_deg": 18.0,
        "notes": "Rewarding high-ground grapple pickup resting cleanly on Bookshelf 4th shelf (Y=13.0).",
    },
    {
        "instance_name": "ITEM_Battery_DeskCorner",
        "asset_name": "ITEM_BatteryPlaceholder",
        "category": "Item",
        "unity_pos": [-5.5, 7.5, 20.2],
        "unity_yaw_deg": -30.0,
        "notes": "Introductory pickup on East side of Desk top (Y=7.5).",
    },
]
