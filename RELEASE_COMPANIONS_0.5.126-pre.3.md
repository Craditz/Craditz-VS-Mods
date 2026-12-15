# Feral Kinship Companions 0.5.126-pre.3

Wide companions that fit a two-block flap now aim for the center of the opening. This helps donkeys, Quarter Horses and direwolves get through a framed 2×2 flap. Give a full-grown Shire a 3×3 opening with enough headroom. Keep both approaches clear.

Flap dimensions, ownership checks and physical collision boxes are unchanged. Existing flaps can stay in place.

Stuck companions now look for a safe space on the same floor as their bed, cart or owner before checking different heights. A roof above the bed no longer qualifies as open floor space. Home and return placement use the same floor preference. Passing through a permitted flap no longer starts a false terrain rescue. Genuine rescues log the animal type and both positions.

## Updating

Back up your world and mods together. Stop the game and server. Replace the old Companions ZIP on both the server and every client with `FeralKinshipCompanions_v0.5.126-pre.3.zip`. Keep Feral Kinship and PetAI installed. Only the installer ZIP belongs in Mods.

## Testing

On Vintage Story 1.22.7 with PetAI 5.1.2 and Feral Kinship 0.5.12-pre.1, a trapped wolf returned beside its bed instead of landing on the roof. With the barn floor blocked, recovery rejected the roof. All three wolves in a separate expedition test returned once with their identities and experience intact.

A connected Docker client with Feverstone Wilds 3.3.0 confirmed a donkey returned to bed level. All 13 flap walks passed across four orientations. These controlled tests did not cover every mod combination.
