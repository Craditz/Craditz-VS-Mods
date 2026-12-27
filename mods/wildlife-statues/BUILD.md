# Building Wildlife Statues 0.4.0-pre.1

For a playable copy, install the [Wildlife Statues ZIP](https://github.com/Craditz/Craditz-VS-Mods/releases/tag/wildlife-statues-v0.4.0-pre.1) and [Statue Shaper 1.5.1](https://mods.vintagestory.at/statueshaper). Keep both ZIPs intact.

To build from this source, start in the folder containing this file. Use Python 3.12 with NumPy, the .NET 10 SDK and a local Vintage Story installation with its API and Survival DLLs. The release used Vintage Story 1.22.7. Supply two external ZIPs.

- [Wildlife Statues 0.3.0](https://github.com/Craditz/Craditz-VS-Mods/releases/download/release-2026-12-16/WildlifeStatues_v0.3.0.zip) supplies the original 1,111 blueprints, icon and earlier catalogue. Using this exact archive preserves previously published blueprints byte for byte.
- [Statue Shaper 1.5.1](https://mods.vintagestory.at/statueshaper) supplies the two reference assemblies. The build checks the SHA-256 of each input ZIP and extracts these references locally. Players need their own copy of Statue Shaper.

```powershell
$env:VINTAGE_STORY = 'C:\Games\Vintagestory'
$env:WILDLIFE_BASE = 'C:\BuildInputs\WildlifeStatues_v0.3.0.zip'
$env:STATUE_SHAPER = 'C:\BuildInputs\statueshaper_1.5.1.zip'
python expansion/make.py build
```

Use a fresh output directory when changing design IDs or removing a finish. The build samples 417 additional blueprints, checks each encoded shape against its voxel source, compiles the optional finish command and packages the results in `output/WildlifeStatues_v0.4.0-pre.1.zip`. The generated catalogue lists the sizes of the new designs alongside the earlier tables.

`expansion/studio.py` registers the designs. `expansion/havens.py` keeps small doorways the same height across different building sizes. `expansion/WildFinish.cs` reads an embedded map only when a player requests a finish. The earlier Python workshop in this directory supplies the shared modelling primitives and blueprint encoder. Run the expansion command above to build this version.

The game and Statue Shaper are separate dependencies. No game or third-party DLLs are distributed with this source.
