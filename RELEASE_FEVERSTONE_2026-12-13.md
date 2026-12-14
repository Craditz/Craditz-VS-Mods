# Feverstone Wilds support for Feral Kinship and Companions

Install **Feral Kinship 0.5.12-pre.1** and **Companions 0.5.124-pre.1** together on client and server. Replace the previous ZIPs and keep a matching backup of your world and mods before updating. Tested on Vintage Story 1.22.7 with PetAI 5.1.2 and Feverstone Wilds 3.3.0. Both dependencies are distributed separately. Feverstone is optional.

## Direwolves

- PetAI's Magic Bone now works on wild adult direwolves. Pups retain their food taming route.
- A newly tamed direwolf joins the Pack Ledger and offers a name without an extra claim click. Owner hits no longer hurt it. Environmental damage still applies.
- Use the Companion Journal for ground orders. With an empty hand, right-click the head of a claimed adult or crouch and right-click its body. An equipped saddle enables the Journal's Mount action. Ordinary saddle interaction still works.

## Compatibility

The pair adds kin recognition and Companion support for Feverstone direwolves, bison, cockatrices, ostriches, griffons, Shires, Quarter Horses and donkeys. Feverstone keeps its equipment, riding and recovery systems. Keep using each species' usual taming or claiming method. The adult Magic Bone change applies specifically to direwolves.

## Checks

Docker tests covered Magic Bone use on an adult male, adult female and pup in singleplayer and on a dedicated server with a connected client. Checks included ownership, naming, damage protection, Follow, a pup surviving a server restart, and saddled and unsaddled interactions. Command checks covered 28 variants. Optimum 0.4.8 passed autosave and restart checks without Feverstone installed.

In a separate singleplayer check, a generation-zero pup accepted four pieces of raw poultry across four feeds and immediately opened naming. The test advanced the game clock between feeds.

This prerelease has not been tested with multiple simultaneous players or every third-party mod combination.
