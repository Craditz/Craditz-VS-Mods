# Tamables: FOTSA 0.9.4-pre.1

Fixed a server error that could repeat every tick when an animal despawned without removal details. Tamables now skips the diagnostic when those details are missing so Tamables and PetAI can finish cleanup. Normal removal messages still appear. Chunk unloads and disconnects stay quiet.

Replace the previous Tamables ZIP on the server and clients. Keep PetAI 5.1.1 or later and your supported Fauna of the Stone Age packs installed.

Tested on Vintage Story 1.22.7 with PetAI 5.1.2 and Cervinae 0.1.17. The dedicated server probe reproduced 128 errors in 128 calls on 0.9.3 and zero on this preview. The original modpack was not tested.
