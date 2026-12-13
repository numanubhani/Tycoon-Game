# Business Empire – Rise of a Tycoon

Realistic 3D business tycoon / life sim for **Android (landscape)**, built solo with AI assistance.

| | |
|---|---|
| Engine | Unity 6.7 LTS (6000.7.0f1), **URP** |
| Language | C# |
| 3D art | Blender → FBX → Unity |
| Platform | Android first, PC later |
| Orientation | **Landscape only** (Landscape Left + Right, auto-rotate) |

## Repo layout

```
Tycoon-Game/
├── BusinessEmpire/          Unity project (open this folder in Unity Hub)
│   └── Assets/_Project/     ALL of our own content lives here
├── Blender/Source/          .blend source files (one asset per file)
├── Docs/                    Design docs, plans
├── Tools/                   Backup script and other helpers
└── Backups/                 Local dated zips (git-ignored, never pushed)
```

### Assets/_Project

| Folder | What goes in it |
|---|---|
| `Art/` | Imported models (FBX) by type: Buildings, Characters, Vehicles, Props, Products, Environments, Greybox |
| `Materials/` | Materials (Greybox, Environment, Props) |
| `Textures/` | Texture files |
| `Prefabs/` | Prefabs (Greybox, Buildings, Props, Characters, Vehicles, UI) |
| `Scenes/Prototypes` | Test scenes (e.g. `M1_TestRoom`) |
| `Scenes/Main` | Real game scenes |
| `Scripts/<System>` | C# per system: Core, Player, Vehicles, Business, Employees, Customers, Economy, Inventory, Suppliers, Missions, CCTV, UI, SaveSystem, Editor |
| `Data/` | ScriptableObject definitions: Businesses, Products, EmployeeRoles, Upgrades, Missions |
| `Animations/`, `Audio/`, `UI/` | As named |

## Conventions – one asset, one file

- **One C# class per `.cs` file**, file name = class name (`PlayerController.cs`).
- **One prefab per object** (`Wall_Window_3m.prefab`, `Shelf_Grocery_1m2.prefab`).
- **One `.blend` file per asset** in `Blender/Source/<Type>/`, exported to one FBX in `Assets/_Project/Art/<Type>/`.
- **One ScriptableObject asset per definition** (`Product_Milk.asset`, `Role_Cashier.asset`).
- Names: `PascalCase`, `Type_Name_Variant` for art and prefabs. No spaces.
- Always commit the `.meta` file together with its asset.
- Greybox first: no final art until the milestone's exit criterion passes.

## Backups

Two layers:

1. **GitHub** – commit and push after every working change.
2. **Local zips** – double-click `Tools/Backup.bat` (or run `Tools/Backup-Project.ps1`).
   Creates `Backups/BusinessEmpire_YYYY-MM-DD_HHmm.zip` with Assets, Packages,
   ProjectSettings, Blender sources and Docs.
   Optional: `-Destination "D:\TycoonBackups"` to save on another drive, `-Keep 30` to keep only the newest 30.

Make a backup before big changes (package upgrades, Unity upgrades, large refactors).

## Git

- Large binaries (FBX, blend, textures, audio, fonts, PDFs) go through **Git LFS** – see `.gitattributes`.
  GitHub Desktop includes Git LFS.
- Unity settings: Asset Serialization = **Force Text**, Version Control = **Visible Meta Files**.

## Milestones

| | Milestone | Exit criterion |
|---|---|---|
| M0 | Pre-production | MVP scope + backlog approved |
| M1 | Player prototype | Player moves and interacts reliably on device |
| M2 | Grocery environment (greybox) | Walkable store, correct scale |
| M3 | Checkout loop | One customer purchase works end-to-end |
| M4 | Inventory & economy | Sales and stock stay consistent |
| M5 | Employees | Staff visibly perform tasks |
| M6 | Daily loop | A full in-game day can be played and saved |
| M7 | Driving & home | Travel home ↔ store |
| M8 | Management tools | Phone, reports, CCTV within budget |
| M9 | Second business | Restaurant linked by supply chain |
| M10 | Monetization | Test purchases and ad rewards work |
| M11 | Release candidate | Stable build for staged release |
