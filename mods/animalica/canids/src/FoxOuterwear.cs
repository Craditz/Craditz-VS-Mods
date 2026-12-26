using Vintagestory.API.Common;
using Vintagestory.API.MathTools;

namespace Animalica.Canids;

public sealed partial class FoxWardrobeSystem
{
    // The fox's LowerTorso is the 4x4x4 chest. UpperTorso is the narrower
    // 5x3.5x3.5 rear section, with its pivot inside the last .6 of the chest.
    private const string Shoulder = Clothing + "shoulder/";

    private static void ShortenNeckline(ShapeElement[] roots)
    {
        foreach (var piece in roots)
        {
            if (piece.StepParentName != "Neck" ||
                !(HasName(piece, "hidecollar") || HasName(piece, "CollarOrigin")) ||
                piece.From is not { Length: 3 } from || piece.To is not { Length: 3 } to ||
                to[0] - from[0] < 3) continue;
            // Seraph collar bands span the whole neck and enter the jaw when it turns.
            piece.RotationOrigin = [1.87, 1.5, 1.5];
            piece.ScaleX *= .29;
        }
    }

    private static bool FitOuterwear(Shape garment, ShapeElement[] roots, string path, string item)
    {
        if (!path.StartsWith(Shoulder, StringComparison.Ordinal) ||
            !item.StartsWith("clothes-shoulder-", StringComparison.Ordinal)) return false;
        string shape = path[Shoulder.Length..];
        string style = item["clothes-shoulder-".Length..];
        var rear = roots.FirstOrDefault(r => r.StepParentName == HindTorso && HasName(r, "UpperTorsoOrigin"));
        if (rear == null) return false;
        if (style == "forlorn-sash" && shape == "sash-simple" && garment.Animations is not { Length: > 0 } &&
            roots.Length == 3 && Parts(roots).FirstOrDefault(e => HasName(e, "SashRightSide")) is { } strip &&
            Material([strip]) is { } linen)
        {
            // Bring the linen over one shoulder. Both sloping sections run
            // from the withers towards the belly, clear of the swinging leg.
            garment.Elements =
            [
                Box("FoxSashShoulder", FrontTorso, [.34, 4.05, -.2], [1.26, 4.26, 4.2], linen),
                Box("FoxSashDiagonalL", FrontTorso, [2.97, -.2, -.24], [3.77, 4.45, -.06], linen, 32),
                Box("FoxSashDiagonalR", FrontTorso, [2.97, -.2, 4.06], [3.77, 4.45, 4.24], linen, 32),
                Box("FoxSashReturn", FrontTorso, [2.86, -.27, -.22], [3.78, -.09, 4.22], linen),
                Box("FoxSashFold", FrontTorso, [2.44, .38, 4.22], [3.48, 1.06, 4.36], linen, 9)
            ];
            return true;
        }

        // Opaque rectangles in the vanilla garment's own texture. The transparent
        // cutouts in the Seraph sleeve and waist regions otherwise land on the spine.
        float[]? cloth = (style, shape) switch
        {
            ("acrobat", "cape") => [17, 5.5f, 23, 7.5f],
            ("surgeon", "cape") => [17, 5.5f, 23, 8.5f],
            ("royal-fur", "cape") => [17, 5.5f, 23, 13.5f],
            ("scribe", "cape-hood") => [17.5f, 5.5f, 22.5f, 8],
            ("embroidered-collar", "embroidered-collar") => [.5f, 1.5f, 3, 10],
            ("noble-fur-collar", "noble-fur-collar") => [1, 1, 12, 12],
            ("rawhidewrap", "rawhidewrap") => [0, 0, 8, 8],
            ("furwrap", "furwrap") => [1, 2, 13, 14],
            ("forestponcho", "cape") => [17, 5.5f, 23, 14],
            ("hunter-poncho", "cape") => [17.5f, 5.5f, 22.5f, 11],
            ("hooded-cape", "shortsleeve") => [17, 5.5f, 23, 20],
            ("marketeer", "cape-hood") => [1, 5.5f, 7, 11.5f],
            ("miner", "cape-hood") => [17.5f, 5.5f, 22.5f, 11],
            ("survivor", "cape-hood") => [17, 5.5f, 23, 12],
            ("popinjay", "cape") => [18.5f, 5.5f, 23, 10.5f],
            ("shortsleeve-pearl-moonrobe", "cape") => [17, 5.5f, 23, 13],
            ("longsleeve-pearl-moonrobe" or "mooncloth-robe", "longsleeve") => [17, 5.5f, 23, 13.5f],
            ("wanderer", "longsleeve") => [18, 5.5f, 23, 16],
            ("ruralhunter", "longsleeve-hood") => [17, 5.5f, 23, 20],
            ("aristocrat-mantle" or "minstrel-coat", "shortsleeve-extended") => [17, 5.5f, 23, 20],
            ("squire-tunic", "shortsleeve-extended") => [17, 6.5f, 23, 20],
            _ => null
        };
        if (cloth == null || Material([rear]) is not { } fabric) return false;
        var front = roots.FirstOrDefault(r => r.StepParentName == FrontTorso && HasName(r, "LowerTorsoOrigin"));
        if (style is "furwrap" or "rawhidewrap" or "noble-fur-collar" or "embroidered-collar"
            or "acrobat" or "surgeon" or "royal-fur" or "scribe")
        {
            if (garment.Animations is { Length: > 0 } || !roots.Any(r => r.StepParentName == "UpperArmR") ||
                roots.Any(r => r.StepParentName is not ("UpperTorso" or "LowerTorso" or "UpperArmL" or
                    "UpperArmR" or "UpperFootL" or "UpperFootR" or "Head" or "Neck"))) return false;
            FitMantle(garment, roots, style, fabric, cloth);
            return true;
        }
        if (front?.FacesResolved?[BlockFacing.UP.Index] is not { Enabled: true } ||
            rear.FacesResolved?[BlockFacing.EAST.Index] is not { Enabled: true, Uv.Length: 4 } back ||
            !string.Equals(back.Texture, fabric.Texture, StringComparison.Ordinal)) return false;
        ShortenNeckline(roots);
        if (style is "forestponcho" or "hunter-poncho" or "hooded-cape" or "marketeer"
            or "miner" or "survivor" or "popinjay")
        {
            TrimTops(roots, EnumCharacterDressType.Shoulder);
            FitLongDrape(garment, roots, style, back, cloth);
            return true;
        }

        // Keep sleeves, buttons and the moving hems on their original rig.
        TrimTops(roots, EnumCharacterDressType.Shoulder);
        MapBack(front, rear, back, cloth);
        if (shape == "shortsleeve-extended")
        {
            foreach (var tile in Parts([front]).Where(e => HasName(e, "shouldertextureFrontTile") ||
                HasName(e, "shouldertextureBackTile")))
            {
                tile.RotationOrigin = [tile.From![0], tile.To![1], tile.From[2]];
                tile.ScaleY = .33;
            }
            var side = CapeFabric(back, [11, 9.5f, 17, 14], 90);
            foreach (var torso in new[] { front, rear })
            {
                torso.FacesResolved![BlockFacing.NORTH.Index] = side;
                torso.FacesResolved[BlockFacing.SOUTH.Index] = CapeFabric(side, side.Uv!, 270);
            }
        }
        return true;
    }

    private static void MapBack(ShapeElement chest, ShapeElement rump, ShapeElementFace material, float[] uv)
    {
        float mid = uv[1] + .45f * (uv[3] - uv[1]);
        chest.FacesResolved![BlockFacing.UP.Index] = CapeFabric(material, [uv[0], uv[1], uv[2], mid], 270);
        rump.FacesResolved![BlockFacing.UP.Index] = CapeFabric(material, [uv[0], mid, uv[2], uv[3]], 270);
    }

    private static void FitMantle(Shape garment, ShapeElement[] roots, string style, ShapeElementFace material, float[] uv)
    {
        bool collar = style is "noble-fur-collar" or "embroidered-collar";
        bool hide = style is "furwrap" or "rawhidewrap";
        bool hood = style == "scribe";
        double end = collar ? 1.35 : hood ? 1.94 : hide ? 3.60 : 3.02;
        double hem = collar ? 3.15 : hide ? 1.62 : 2.40;
        var fabric = CapeFabric(material, uv, 0);
        var edge = CapeFabric(material, [uv[0], uv[3] - .5f, uv[2], uv[3]], 0);
        var parts = roots.Where(r => r.StepParentName == "Head").ToList();
        parts.Add(Box("FoxMantleYoke", FrontTorso, [-.13, 4.04, -.18], [end, 4.22, 4.18], edge));
        parts[^1].FacesResolved![BlockFacing.UP.Index] = CapeFabric(material, uv, 270);
        foreach (bool left in new[] { true, false })
        {
            string side = left ? "L" : "R";
            double z = left ? -.21 : 4.07;
            parts.Add(Box("FoxMantle" + side, FrontTorso, [-.12, hem, z], [end, 4.14, z + .14], fabric));
            parts.Add(Box("FoxMantleHem" + side, FrontTorso, [-.13, hem - .12, z - .018], [end - .04, hem + .06, z + .16], edge));
            double start = left ? -.16 : 2.93;
            parts.Add(Box("FoxMantleChest" + side, FrontTorso, [-.23, hem - .24, start], [-.10, 4.13, start + 1.23], fabric));
            if (hide)
                for (int j = 0; j < 4; j++)
                {
                    double x = .07 + j * .82;
                    parts.Add(Box("FoxPeltFringe" + side + j, FrontTorso,
                        [x, hem - (j % 2 == 0 ? .38 : .61), z], [x + .72, hem - .11, z + .14], fabric));
                }
        }
        // A folded band on the moving neck leaves the face and ear anchors clear.
        parts.Add(Box("FoxMantleFold", "Neck", [1.41, 2.98, -.04], [2.23, 3.28, 3.04], fabric));
        parts.Add(Box("FoxMantleThroat", "Neck", [1.41, -.26, -.08], [2.23, .09, 3.08], fabric));
        parts.Add(Box("FoxMantleNear", "Neck", [1.41, .06, -.23], [2.23, 3.20, .04], fabric));
        parts.Add(Box("FoxMantleFar", "Neck", [1.41, .06, 2.96], [2.23, 3.20, 3.23], fabric));
        garment.Elements = parts.ToArray();
    }

    private static void FitLongDrape(Shape garment, ShapeElement[] roots, string style, ShapeElementFace material, float[] uv)
    {
        var pieces = roots.ToList();
        var edge = CapeFabric(material, [uv[0], uv[3] - .5f, uv[2], uv[3]], 0);
        float mid = uv[1] + .45f * (uv[3] - uv[1]);
        bool longCape = style == "hooded-cape";
        void Section(string label, string bone, double x, double end, double top, double lo, double hi, float v, float bottom)
        {
            float[] panel = [uv[0], v, uv[2], bottom];
            var cap = Box(label + "Back", bone, [x, top - .14, lo], [end, top, hi], edge);
            cap.FacesResolved![BlockFacing.UP.Index] = CapeFabric(material, panel, 270);
            pieces.Add(cap);
            foreach (bool near in new[] { true, false })
            {
                string side = near ? "Near" : "Far";
                double z = near ? lo - .05 : hi - .09;
                double y = top - (longCape ? 2.43 : 1.84);
                var drop = Box(label + side, bone, [x, y, z], [end, top - .07, z + .14], edge);
                drop.FacesResolved![near ? BlockFacing.NORTH.Index : BlockFacing.SOUTH.Index] =
                    CapeFabric(material, panel, near ? 90 : 270);
                pieces.Add(drop);
                pieces.Add(Box(label + side + "Border", bone, [x, y - .14, z - .02], [end, y + .03, z + .16], edge));
            }
        }
        Section("FoxDrapeFront", FrontTorso, -.13, 4.12, 4.21, -.21, 4.21, uv[1], mid);
        // The hind legs reach -.30 and 3.90 before the walk animation.
        Section("FoxDrapeRear", HindTorso, .48, 4.87, 3.75, -.43, 4.03, mid, uv[3]);
        garment.Elements = pieces.ToArray();
    }

    private static bool FitHipWrap(Shape garment, ShapeElement[] roots, string path, string item)
    {
        bool silk = item == "clothes-waist-fortune-teller-hip-scarf";
        if (!(silk || item == "clothes-waist-regalwrap") ||
            path != Clothing + "waist/" + item["clothes-waist-".Length..] ||
            roots is not [{ StepParentName: FrontTorso, Children: { Length: > 0 } children } waist] ||
            !HasName(waist, "Waist") || garment.Animations is { Length: > 0 } ||
            Material([waist]) is not { } source) return false;
        var tails = children.Where(c => HasName(c, silk ? "scarf-" : "Tie")).ToArray();
        if (tails.Length != 2) return false;
        var fabric = CapeFabric(source, silk ? [0, 2, 6, 6] : [0, 4, 4.5f, 5], 0);
        var pieces = new List<ShapeElement>
        {
            Box("FoxWrapBack", HindTorso, [.94, 3.58, -.24], [2.12, 3.78, 3.74], fabric),
            Box("FoxWrapBelly", HindTorso, [.94, -.26, -.24], [2.12, -.08, 3.74], fabric),
            Box("FoxWrapNear", HindTorso, [.94, -.08, -.25], [2.12, 3.60, -.09], fabric),
            Box("FoxWrapFar", HindTorso, [.94, -.08, 3.59], [2.12, 3.60, 3.75], fabric)
        };
        if (silk)
        {
            var trim = children.FirstOrDefault(c => HasName(c, "plate"));
            if (trim == null || Material([trim]) is not { } gold) return false;
            for (int i = 0; i < 5; i++)
            {
                double z = -.12 + .77 * i;
                pieces.Add(Box("FoxHipPlate" + i, HindTorso, [1.06, 3.77, z], [1.98, 3.88, z + .64], gold));
            }
            foreach (var tail in tails)
            {
                bool back = HasName(tail, "back");
                pieces.Add(Mount(tail, "FoxHip" + tail.Name, HindTorso,
                    [back ? .78 : .98, back ? .30 : 1.15, back ? 3.99 : -.32],
                    [.55, .58, back ? .41 : .59], 0, 90));
            }
        }
        else
        {
            var stripe = CapeFabric(source, [0, 0, 4.5f, 1], 0);
            pieces.Add(Box("FoxRegalStripe", HindTorso, [1.30, 3.77, -.25], [1.67, 3.84, 3.75], stripe));
            for (int i = 0; i < 2; i++)
                pieces.Add(Mount(tails[i], "FoxBeadedTie" + i, HindTorso,
                    [1.18 + .61 * i, -.68 + .45 * i, 3.91], [.7, .68, .67], i == 0 ? -6 : 8));
        }
        garment.Elements = pieces.ToArray();
        return true;
    }
}
