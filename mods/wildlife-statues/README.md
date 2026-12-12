# Wildlife Statues · The Sacred Grove

Install the Wildlife Statues ZIP alongside [Statue Shaper 1.5.0](https://mods.vintagestory.at/statueshaper). In a statue controller's **Build** tab, choose **Wildlife Statues** in the Source filter.

The Sacred Grove collects 1,111 carving blueprints including the original Stone Garden. Pick a chiselable material for each piece. See `CATALOGUE.md` for X × Y × Z dimensions and occupied stone blocks. Allow an extra space for the controller.

Search for **Shrine** to find ten dedications. Each has Pristine, Ancient, Overgrown, Damaged, Ruined and Reclaimed versions. Small shrines are offering tables, Medium adds a bust, Large adds a colonnade and Colossal opens the forecourt. Look for **Temple** and **Ruins** for the eight additional sanctuaries. Their steps, animal ornaments, vines and loose masonry are carved from the same block material. Bowls, altars, birdbaths, lanterns and spouts are decorative sculptures.

For an animal trail use **Tracks** in one size. Line up the edges of consecutive pavers. The recessed paths run from the near edge toward the far edge. Left and Right turn a quarter circle. Seal is raised and Sunken is recessed. Friezes and laurels are for walls.

| Size | Suggested frame and controller | Height limit | Maximum frames |
| --- | --- | ---: | ---: |
| Small | Plain | 2 | 4 |
| Medium | Braced | 4 | 16 |
| Large | Monument | 8 | 64 |
| Colossal | Colossus | 32 | 1,024 |

Allow space for the controller against the outside edge. A full rectangle of frames measuring X by Z is sufficient. The first six designs retain their original names and sizes for compatibility.

| Original carving | Tabletop | Monument |
| --- | --- | --- |
| Seated Fox | Plain | Braced |
| Howling Wolf | Plain | Braced |
| Alert Hare | Plain | Braced |

The blueprint defines the shape. The blocks you carve supply the stone or wood. For a quick creative test, select a blueprint, place a chiselable block in the frame footprint, and Shift-right-click that material with the **Statue Auto Chisel**. Use the ghost to check orientation and the needed columns first.

The sculptures were modeled for this pack. Statue Shaper and the blueprint format are by M0jo.

For the gate, face the fox carvings toward the approach. Its large and colossal sizes have an open passage. The Wolf Moon Relief has a flat back. Look down on Circling Koi to see the fish chasing each other. The full-size stag and eagle require especially large work sites.

To regenerate the add-on from source, use Python with NumPy and Pillow. Run `python qa/etch.py` for parallel sampling of the expansion, then `python build.py`. The ZIP goes under `output/`. The gallery fixture under `qa/` is only for making the test world.
