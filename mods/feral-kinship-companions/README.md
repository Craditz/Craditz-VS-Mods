# Feral Kinship Companions

## [Testing build 0.5.127-pre.7](https://github.com/Craditz/Craditz-VS-Mods/releases/tag/companions-v0.5.127-pre.7)

**Testing build for Vintage Story 1.22.8**

Companions starts again on 1.22.8. Packs can leave on expeditions without being placed on hold by the game version check. This preview keeps the Field Journal and aurochs interaction fixes from pre.5.

Back up your world and mods before updating. Replace the old Companions ZIP on the server and each client. Keep Feral Kinship and PetAI installed and use only one Companions version at a time.

Download `FeralKinshipCompanions_v0.5.127-pre.7.zip` to play.

To build this preview from source, pass `-p:FeralKinshipUiVariant=field-journal` to dotnet build.

## [Optional preview 0.5.127-pre.5](https://github.com/Craditz/Craditz-VS-Mods/releases/tag/companions-v0.5.127-pre.5)

Switching between Family and Talents keeps the mouse free until the journal closes. An owner can open the journal by interacting empty-handed with the back of an unsaddled adult Eurasian aurochs from Tamables FotSA. With a saddle the back interaction still mounts the animal. This preview uses the Field Journal build, while stable uses Warm Journal. To build the preview from source, pass `-p:FeralKinshipUiVariant=field-journal` to dotnet build.

Back up your world and matching mods together before updating. Replace the old ZIP. Use the same Companions version on client and server, with Feral Kinship and PetAI. Install only one Companions ZIP.

## [Stable 0.5.126](https://github.com/Craditz/Craditz-VS-Mods/releases/tag/release-2026-12-16)

This includes the changes through 0.5.126-pre.3. Feverstone Wilds direwolves can join the pack. Eligible companions stranded after a completed expedition can return when their original body is found. Keep the cart and original area loaded during the retry. Stuck companions look for space on the same floor before changing height. Wide companions aim for the middle of a two-block flap. Give adult Shires a clear 3×3 opening.

Back up your world and matching mods together before updating. Replace the old ZIP. Use the same Companions version on client and server, with Feral Kinship and PetAI. Install only one Companions ZIP.

## [Preview 0.5.126-pre.3](https://github.com/Craditz/Craditz-VS-Mods/releases/tag/companions-v0.5.126-pre.3)

Companions look for safe footing on the same floor first during recovery. Wide companions aim for the center of a two-block flap. Full-grown Shires need a clear 3×3 opening.

[Installation and tests](../../RELEASE_COMPANIONS_0.5.126-pre.3.md)

## [Preview 0.5.125-pre.3](https://github.com/Craditz/Craditz-VS-Mods/releases/tag/companions-v0.5.125-pre.3)

Healthy companions stuck on “Awaiting safe return” can now come home automatically when the server can match the original animal to its owner and pending expedition. The animal keeps its identity and recorded experience. Conflicting records stay on hold to prevent duplicates.

[Installation and tests](../../RELEASE_COMPANIONS_0.5.125-pre.3.md)

## [Preview 0.5.124-pre.1](https://github.com/Craditz/Craditz-VS-Mods/releases/tag/companions-v0.5.124-pre.1)

Adds Feverstone Wilds companion enrollment, ground orders and Journal mounting. Wild adult direwolves can be tamed with PetAI's Magic Bone. A newly tamed direwolf receives its owner, Pack Ledger entry and naming prompt together. Owner hits are blocked while environmental damage remains active. Includes the recent juvenile behavior, dialogue and Optimum fixes.

Install with Feral Kinship 0.5.12-pre.1. Back up the world and matching mods before updating.

[Installation and testing](../../RELEASE_FEVERSTONE_2026-12-13.md)

## Earlier releases

**Vintage Story: 1.22.x.**

i gave the animals a roster, a cart and things to do. they now have better organization than the human.

companion work, care, training, expeditions and persistent identity for supported animals. version 0.5.100 repairs owned growth handoffs, preserves intermediate-stage points and tracks replacements while they register. thanks to Shimmercat for the missing guard. animals already Held by an earlier failed growth transition still need separate recovery.

## what is here

source version **0.5.126-pre.3**, with its matching selected assets. clone with Git LFS so the models, textures and sounds arrive as files rather than pointer slips.

## bring these along

- `game`: `1.22.0` or later
- `feralkinship`: `0.5.5` or later

keep a complete matching world/profile/mod backup before updating. rollback means restoring that set together; an older DLL alone is not a safe downgrade. broader multiplayer/provider coverage and recovery of previously Held growth identities remain limited.

## the small print by the den door

release approval and test scope are recorded in the release inventory. compiling this source checks the public build layout; it does not make the rebuilt DLL the accepted installer or prove new gameplay. downloadable installers retain their original bytes. dependency libraries stay external.

[build notes](../../BUILD.md) · [release inventory](../../RELEASE_2026-11-04.md) · [license](../../LICENSE) · [third-party notices](../../THIRD_PARTY_NOTICES.md)

## the patch-number gate

the fox lowered the patch-number gate. the companions keep the same bodies, jobs, saves and native-engine checks. Stable **0.5.101** was approved for release; game minimum **1.22.0**. See [the release record](../../RELEASE_2026-11-06.md).
