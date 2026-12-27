using System.IO.Compression;
using StatueShaper.Blocks;
using StatueShaper.Cbp;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;
using Vintagestory.GameContent;

namespace WildlifeStatues;

public sealed class WildFinish : ModSystem
{
    public override void StartServerSide(ICoreServerAPI api)
    {
        api.ChatCommands.Create("wildfinish")
            .WithDescription("Aim at a finished Wildlife Statues controller to apply its artist's palette. Use stone to restore the original material.")
            .RequiresPlayer().RequiresPrivilege(Privilege.buildblocks)
            .WithArgs(api.ChatCommands.Parsers.OptionalWordRange("finish","color","stone"))
            .HandleWith(args =>
            {
                var player=args.Caller.Player;
                if(player.WorldData.CurrentGameMode!=EnumGameMode.Creative)
                    return TextCommandResult.Error("Wildlife finishes require Creative mode.");
                var world=api.World;
                var pos=player.CurrentBlockSelection?.Position;
                if(pos==null || world.BlockAccessor.GetBlockEntity(pos) is not BlockEntityStatueController controller)
                    return TextCommandResult.Error("Aim at the Statue Shaper controller for the finished carving.");
                bool CanBuild(BlockPos p)=>world.Claims.TestAccess(player,p,EnumBlockAccessFlags.BuildOrBreak)==EnumWorldAccessResponse.Granted;
                if(!CanBuild(pos)) return TextCommandResult.Error("No build access at this controller.");
                bool color=args[0] as string!="stone";
                try
                {
                    if(controller.Origin.IsNone) throw new InvalidDataException("Attach the controller to a frame first.");
                    var bp=controller.CurrentBlueprint().Match(b=>b,()=>throw new InvalidDataException("Select a Wildlife Statues design first."));
                    var tr=controller.CurrentTransform();
                    if(controller.BlueprintFits(bp.Cells,tr).IsFail) throw new InvalidDataException("This blueprint no longer fits the frame.");
                    var changed=Apply(world,bp,tr,controller.WorldPosForCell(0,0,0),color,CanBuild);
                    var mode=color?"color":"stone";
                    api.Logger.Notification("[WildlifeStatues] {0} {1} at {2}, {3} blocks changed.",bp.Id,mode,pos,changed);
                    return TextCommandResult.Success($"Wildlife Statues · {mode} · {changed} blocks changed.");
                }
                catch(InvalidDataException e) {return TextCommandResult.Error(e.Message);}
            });
    }

    // Labels are embedded compressed per sculpture. No world hooks or global mask cache.
    private static string[] ReadPalette()
    {
        using var stream=typeof(WildFinish).Assembly.GetManifestResourceStream("palette.txt")
            ?? throw new InvalidDataException("Palette not found.");
        using var reader=new StreamReader(stream);
        return reader.ReadToEnd().Replace("\r","").TrimEnd('\n').Split('\n');
    }

    // Shared with the private gallery verifier. A fixed mask defines both the topology and the color regions.
    public static int Apply(IWorldAccessor world,ChiselBlueprint bp,BlueprintTransform tr,BlockPos origin,
                           bool color,System.Func<BlockPos,bool> allowed,bool verifyOnly=false)
    {
        const string prefix="wildlifestatues:";
        if(!bp.Id.StartsWith(prefix+"hh-",StringComparison.Ordinal))
            throw new InvalidDataException("Choose a Hearth and Hollow design with a color finish.");
        using var stream=typeof(WildFinish).Assembly.GetManifestResourceStream(bp.Id[prefix.Length..])
            ?? throw new InvalidDataException("This sculpture is a single-material design. See the finish column in the catalogue.");
        using var gz=new GZipStream(stream,CompressionMode.Decompress);
        int w=gz.ReadByte(),h=gz.ReadByte(),d=gz.ReadByte();
        var cells=bp.Cells;
        if(w!=cells.SizeX||h!=cells.SizeY||d!=cells.SizeZ||cells.Res!=16||w<1||h<1||d<1||Math.Max(w,Math.Max(h,d))>10)
            throw new InvalidDataException("The installed blueprint does not match the finish.");
        var map=new byte[w*h*d*4096];
        gz.ReadExactly(map);
        if(gz.ReadByte()!=-1) throw new InvalidDataException("Invalid material map.");
        int[] extent=[w*16,h*16,d*16],stride=[1,w*d*256,w*16],step=new int[3];
        int start=0;
        for(int i=0;i<3;i++)
        {
            int axis="XYZ".IndexOf(tr.Code[2*i+1]);
            bool reverse=tr.Code[2*i]=='-';
            if(reverse) start+=(extent[axis]-1)*stride[axis];
            step[i]=reverse?-stride[axis]:stride[axis];
        }
        var codes=ReadPalette();
        var observed=new int[codes.Length];
        var edits=new List<(BlockEntityChisel block,int offset)>();
        var size=tr.TransformSize(cells);
        var access=world.BlockAccessor;
        // Preflight every occupied block, including single-material feet, before writing any block.
        for(int y=0;y<size.Y;y++)
        for(int z=0;z<size.Z;z++)
        for(int x=0;x<size.X;x++)
        {
            if(!tr.CellFilled(cells,x,y,z)) continue;
            var pos=origin.AddCopy(x,y,z);
            if(!allowed(pos)) throw new InvalidDataException("Build access is needed throughout the carving.");
            if(access.GetBlockEntity(pos) is not BlockEntityChisel block)
                throw new InvalidDataException($"Finish carving first. Missing chisel block at {pos}.");
            block.BeginEdit(out var solid,out var labels);
            int offset=start+16*(x*step[0]+y*step[1]+z*step[2]);
            bool changeable=false;
            for(int j=0;j<16;j++)
            for(int k=0;k<16;k++)
            for(int i=0;i<16;i++)
            {
                var label=map[offset+i*step[0]+j*step[1]+k*step[2]];
                if(solid[i,j,k]!=(label!=0)) throw new InvalidDataException($"The shape differs from the blueprint at {pos}.");
                if(label==0) continue;
                if(label>=codes.Length || labels[i,j,k]>=block.BlockIds.Length)
                    throw new InvalidDataException("Invalid material index.");
                int id=block.BlockIds[labels[i,j,k]];
                if(id<=0 || (observed[label]!=0 && observed[label]!=id))
                    throw new InvalidDataException("Custom materials detected. Use one base material on the entire carving.");
                observed[label]=id;
                changeable|=label>1;
            }
            if(changeable) edits.Add((block,offset));
        }
        int original=observed[1];
        if(original==0 || edits.Count==0) throw new InvalidDataException("No matching color regions were found.");
        int[] palette=new int[codes.Length];
        palette[1]=original;
        bool plain=true,painted=true;
        for(int i=2;i<codes.Length;i++)
        {
            if(observed[i]==0) continue;
            var mat=world.GetBlock(new AssetLocation("game",codes[i]));
            if(mat==null || mat.Id<=0) throw new InvalidDataException("Missing vanilla material "+codes[i]);
            palette[i]=mat.Id;
            plain&=observed[i]==original;
            painted&=observed[i]==mat.Id;
        }
        if(color?painted:plain) return 0;
        if(verifyOnly||!(plain||painted)) throw new InvalidDataException("Existing materials differ from both supported finishes.");
        int changedBlocks=0;
        foreach(var (block,offset) in edits)
        {
            block.BeginEdit(out var solid,out var labels);
            var ids=new List<int>();
            var qty=new ushort[codes.Length];
            bool changed=false;
            for(int j=0;j<16;j++)
            for(int k=0;k<16;k++)
            for(int i=0;i<16;i++)
            {
                if(!solid[i,j,k]) continue;
                int id=color?palette[map[offset+i*step[0]+j*step[1]+k*step[2]]]:original;
                changed|=id!=block.BlockIds[labels[i,j,k]];
                int index=ids.IndexOf(id);
                if(index<0) {index=ids.Count;ids.Add(id);}
                labels[i,j,k]=(byte)index;
                qty[index]++;
            }
            if(!changed) continue;
            changedBlocks++;
            var oldLight=block.GetLightHsv(access);
            block.BlockIds=ids.ToArray();
            block.AvailMaterialQuantities=qty[..ids.Count];
            block.EndEdit(solid,labels);
            block.RegenSelectionBoxes(world,null);
            if(!block.GetLightHsv(access).SequenceEqual(oldLight))
            {
                if(oldLight[2]>0) access.RemoveBlockLight(oldLight,block.Pos);
                // Same-block exchange preserves the chisel entity and queues the game's
                // normal lighting update, as in vanilla lanterns and ground storage.
                if(block.GetLightHsv(access)[2]>0) access.ExchangeBlock(block.Block.Id,block.Pos);
            }
            block.MarkDirty(true);
            access.MarkBlockDirty(block.Pos);
        }
        return changedBlocks;
    }
}
