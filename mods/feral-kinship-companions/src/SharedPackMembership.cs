#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using ProtoBuf;

namespace FeralKinshipCompanions;

[ProtoContract]
public sealed class SharedPackEquity
{
    [ProtoMember(1)] public string Owner = string.Empty;
    [ProtoMember(2)] public long Value;
}

[ProtoContract]
public sealed class RetiredPackCart
{
    [ProtoMember(1)] public string Owner = string.Empty;
    [ProtoMember(2)] public string CreditOwner = string.Empty;
    [ProtoMember(3)] public string Code = string.Empty;
    [ProtoMember(4)] public int X;
    [ProtoMember(5)] public int Y;
    [ProtoMember(6)] public int Z;
    [ProtoMember(7)] public int Dimension;
    [ProtoMember(8)] public bool Credited;
    [ProtoMember(9)] public string PlacementId = string.Empty;
}

internal sealed partial class FoxPackRepository
{
    private readonly Dictionary<string, SharedCompanionPack> sharedPackByMember = new(StringComparer.Ordinal);
    private readonly List<RetiredPackCart> retiredPackCarts = new();

    internal bool LoadSharedPacks(IEnumerable<SharedCompanionPack> packs, IEnumerable<RetiredPackCart>? retired = null)
    {
        sharedPackByMember.Clear(); retiredPackCarts.Clear();
        foreach (RetiredPackCart cart in retired ?? Array.Empty<RetiredPackCart>())
        {
            if (cart == null || string.IsNullOrWhiteSpace(cart.Owner) || string.IsNullOrWhiteSpace(cart.CreditOwner)
                || string.IsNullOrWhiteSpace(cart.Code)) return InvalidMembership();
            retiredPackCarts.Add(cart);
        }
        foreach (SharedCompanionPack pack in packs)
        {
            if (pack == null || string.IsNullOrWhiteSpace(pack.Primary)) return InvalidMembership();
            bool legacy = pack.Members.Count == 0;
            if (legacy) pack.Members = new() { pack.Primary, pack.Joining };
            if (pack.Members.Count < 2 || pack.Members.Any(string.IsNullOrWhiteSpace)
                || pack.Members.Distinct(StringComparer.Ordinal).Count() != pack.Members.Count
                || !pack.Members.Contains(pack.Primary, StringComparer.Ordinal)
                || pack.Members.Any(sharedPackByMember.ContainsKey)
                || pack.AccountingVersion is < 0 or > 1) return InvalidMembership();
            if (pack.AccountingVersion == 1 && (pack.Equity.Count != pack.Members.Count
                || pack.Equity.Any(e => e == null || e.Value < 0 || !pack.Members.Contains(e.Owner, StringComparer.Ordinal))
                || pack.Equity.Select(e=>e.Owner).Distinct(StringComparer.Ordinal).Count()!=pack.Members.Count)) return InvalidMembership();
            if (!legacy && pack.AccountingVersion == 0) return InvalidMembership();
            foreach (string uid in pack.Members) sharedPackByMember.Add(uid,pack);
            if (pack.CartCode.Length > 0)
            {
                retiredPackCarts.Add(new RetiredPackCart { Owner=pack.Joining, CreditOwner=pack.Primary, Code=pack.CartCode,
                    X=pack.CartX,Y=pack.CartY,Z=pack.CartZ,Dimension=pack.CartDimension,Credited=pack.CartCreditIssued,PlacementId=pack.CartPlacementId });
                pack.CartCode=string.Empty;
            }
        }
        return true;
    }

    internal IEnumerable<RetiredPackCart> RetiredCarts() => retiredPackCarts;
    private bool InvalidMembership() { sharedPackByMember.Clear(); retiredPackCarts.Clear(); return false; }
    internal IEnumerable<SharedCompanionPack> SharedPacks() => sharedPackByMember.Values.Distinct();
    internal SharedCompanionPack? SharedPack(string uid) => sharedPackByMember.TryGetValue(uid,out var pack) ? pack : null;
    internal IReadOnlyList<string> PackOwners(string uid) => SharedPack(uid)?.Members.ToArray() ?? new[] {uid};
    internal string PackAccount(string uid) => SharedPack(uid)?.Primary ?? uid;
    internal bool SamePack(string a,string b) => !string.IsNullOrEmpty(a) && !string.IsNullOrEmpty(b)
        && (a==b || (SharedPack(a) is {} p && p.Members.Contains(b,StringComparer.Ordinal)));
    internal IReadOnlyList<FoxPackRecordV2> SharedRoster(string uid,bool archived) => recordsById.Values
        .Where(r=>r.Archived==archived && SamePack(uid,r.OwnerUid)).OrderBy(r=>r.Number).ToList();
    private long PreviewPoints(string uid) => pointsByOwner.TryGetValue(uid,out int points) ? points : recordsById.Values
        .Where(r=>r.OwnerUid==uid && !r.Archived).Sum(r=>(long)Math.Max(0,r.Points));

    private long RefundablePackTalentCost(string uid)
    {
        if (!progressByOwner.TryGetValue(uid,out var progress)) return 0;
        long range=Math.Max(0,progress.PermanentRangeRank), expeditions=Math.Max(0,progress.PermanentExpeditionCapacityRank);
        return range*(range+1)/2 + expeditions*(expeditions+1)/2 + progress.UnlockedPackTalents.Distinct(StringComparer.Ordinal)
            .Select(PackTalentCatalog.GetTalent).Where(t=>t is {Repeatable:false}).Sum(t=>(long)t!.UnlockCost);
    }
    internal long PackRefundedValue(string uid) => PreviewPoints(PackAccount(uid))+RefundablePackTalentCost(PackAccount(uid));

    // Integer largest-remainder settlement conserves every point, even with odd balances.
    // BigInteger avoids multiplication overflow when a long-lived pack has large stakes.
    internal static List<SharedPackEquity> SettleEquity(IReadOnlyList<string> owners,IEnumerable<SharedPackEquity> weights,long total)
    {
        if (total<0 || owners.Count==0) throw new ArgumentOutOfRangeException(nameof(total));
        var byOwner=weights.ToDictionary(e=>e.Owner,e=>Math.Max(0,e.Value),StringComparer.Ordinal);
        BigInteger sum=owners.Aggregate(BigInteger.Zero,(n,o)=>n+(byOwner.TryGetValue(o,out long v)?v:0));
        bool equal=sum.IsZero; if(equal) sum=owners.Count;
        var result=new List<SharedPackEquity>(); var remainders=new List<(int Index,BigInteger Remainder)>();
        long allocated=0;
        for(int i=0;i<owners.Count;i++)
        {
            BigInteger weight=equal?1:(byOwner.TryGetValue(owners[i],out long v)?v:0);
            BigInteger floor=BigInteger.DivRem((BigInteger)total*weight,sum,out var remainder);
            long value=(long)floor; allocated+=value;
            result.Add(new SharedPackEquity { Owner=owners[i],Value=value }); remainders.Add((i,remainder));
        }
        foreach(var row in remainders.OrderByDescending(r=>r.Remainder).ThenBy(r=>r.Index).Take((int)(total-allocated))) result[row.Index].Value++;
        return result;
    }
    internal IReadOnlyList<SharedPackEquity> PreviewSharedEquity(string uid) => SharedPack(uid) is {} pack
        ? SettleEquity(pack.Members,pack.Equity,PackRefundedValue(uid)) : new[] {new SharedPackEquity { Owner=uid,Value=PackRefundedValue(uid) }};
    private void NormalizeEquity(SharedCompanionPack pack)
    {
        pack.Equity=SettleEquity(pack.Members,pack.Equity,PackRefundedValue(pack.Primary)); pack.AccountingVersion=1;
    }
    private void InitializeSharedEquity() { foreach(var pack in SharedPacks()) NormalizeEquity(pack); }
    private void CreditSharedEquity(string uid,long credit)
    {
        if(SharedPack(uid) is not {} pack) return;
        NormalizeEquity(pack);
        if(credit>0) pack.Equity.Single(e=>e.Owner==uid).Value+=credit;
    }
    private void ResetPackTalents(string uid)
    {
        var progress=GetProgress(uid); progress.UnlockedPackTalents.Clear(); progress.PermanentRangeRank=0; progress.PermanentExpeditionCapacityRank=0;
    }
    internal void AppendMergedHistoryBlockers(string a,string b,List<string> blockers)
    {
        a=PackAccount(a);b=PackAccount(b);
        int sites=GetScavengeSites(a).Count+GetScavengeSites(b).Count-FoxScavengeSites.MaximumRememberedSites;
        if(sites>0) blockers.Add($"The combined pack has too many scavenge sites. Finish or abandon {sites} site(s).");
        int reports=GetExpeditionReports(a).Count+GetExpeditionReports(b).Count-MaximumExpeditionReportHistory;
        if(reports>0) blockers.Add($"The combined journals contain too many reports. Remove {reports} old report(s).");
        if(IsPatrolPrepared(a)&&IsPatrolPrepared(b)) blockers.Add("Both packs have an unused patrol preparation. Use one before merging.");
    }
    internal long ProjectMergedPackPoints(string a,string b) => PackRefundedValue(a)+PackRefundedValue(b);
    internal bool MergePackData(string a,string b,FoxPackCairnRecord? joiningCart,string cartCode,string placementId="")
    {
        if(!CanCheckpointRecovery || SamePack(a,b)) return false;
        a=PackAccount(a);b=PackAccount(b);
        long total=ProjectMergedPackPoints(a,b); if(total<0 || total>int.MaxValue) return false;
        string[] members=PackOwners(a).Concat(PackOwners(b)).ToArray();
        var equity=PreviewSharedEquity(a).Concat(PreviewSharedEquity(b)).Select(e=>new SharedPackEquity {Owner=e.Owner,Value=e.Value}).ToList();
        var keep=GetProgress(a);var added=GetProgress(b);
        keep.UnlockedExpeditionTypes=keep.UnlockedExpeditionTypes.Union(added.UnlockedExpeditionTypes,StringComparer.Ordinal).ToList();
        keep.PatrolPrepared|=added.PatrolPrepared;
        ResetPackTalents(a);ResetPackTalents(b);
        SetPackPoints(a,(int)total);SetPackPoints(b,0);
        MovePackJournal(b,a);
        if(joiningCart!=null && cartCode.Length>0) retiredPackCarts.Add(new RetiredPackCart {Owner=b,CreditOwner=a,Code=cartCode,
            X=joiningCart.X,Y=joiningCart.Y,Z=joiningCart.Z,Dimension=joiningCart.Dimension,PlacementId=placementId});
        var shared=new SharedCompanionPack {Primary=a,Joining=members.First(m=>m!=a),Members=members.ToList(),Equity=equity,AccountingVersion=1};
        foreach(string uid in members) sharedPackByMember[uid]=shared;
        try { Save(); } catch { Load(); throw; }
        return true;
    }
    private void MovePackJournal(string from,string to)
    {
        foreach(var site in scavengeSitesById.Values.Where(s=>s.OwnerUid==from)) site.OwnerUid=to;
        if(reportsByOwner.Remove(from,out var reports))
        {
            foreach(var report in reports) report.OwnerUid=to;
            if(reportsByOwner.TryGetValue(to,out var existing)) existing.AddRange(reports); else reportsByOwner[to]=reports;
        }
    }
    internal bool LeavePackData(string uid)
    {
        if(!CanCheckpointRecovery || SharedPack(uid) is not {} pack) return false;
        if(pack.Members.Any(owner=>GetExpeditions(owner).Count>0 || GetWorkCartsForOwner(owner).Count>0 || IsCargoUnloadingActive(owner)
            || GetRecordsForOwner(owner).Any(r=>r.Courier?.Active==true || r.BackpackDeliveryActive || r.PendingBirth
                || r.PendingReturnStatus.Length>0 || r.PendingDepartureStatus.Length>0))) return false;
        if(pack.Primary==uid && GetCairnsForOwner(uid).Any(c=>c.IsPackCart)) return false;
        if(retiredPackCarts.Any(c=>!c.Credited && pack.Members.Contains(c.CreditOwner))) return false;
        var shares=PreviewSharedEquity(uid); long departing=shares.Single(e=>e.Owner==uid).Value;
        long remaining=shares.Where(e=>e.Owner!=uid).Sum(e=>e.Value);
        if(departing>int.MaxValue || remaining>int.MaxValue || HasLoot(uid) || HasPendingRecruitment(uid) || IsPatrolPrepared(uid)) return false;
        string old=pack.Primary;var rest=pack.Members.Where(m=>m!=uid).ToList();
        string next=old==uid?rest[0]:old;
        bool departingNoticesEnabled = AreCartRadiusNotificationsEnabled(uid);
        var progress=GetProgress(old);var routes=progress.UnlockedExpeditionTypes.ToList();
        ResetPackTalents(old);
        foreach(string member in pack.Members) sharedPackByMember.Remove(member);
        if(old!=next)
        {
            // Shared progress moves to the next leader. Notice preferences stay with their players.
            progress.CartRadiusNotificationsEnabled = AreCartRadiusNotificationsEnabled(next);
            progressByOwner.Remove(old);progress.OwnerUid=next;progressByOwner[next]=progress;MovePackJournal(old,next);
        }
        var individual=progressByOwner.TryGetValue(uid,out var own)?own:new FoxPackProgressRecord {OwnerUid=uid};
        individual.CartRadiusNotificationsEnabled = departingNoticesEnabled;
        individual.UnlockedExpeditionTypes=routes;individual.UnlockedPackTalents.Clear();individual.PermanentRangeRank=0;
        individual.PermanentExpeditionCapacityRank=0;individual.PatrolPrepared=false;individual.CargoUnloadingActive=false;
        progressByOwner[uid]=individual;
        SetPackPoints(uid,(int)departing);SetPackPoints(next,(int)remaining);
        if(rest.Count>1)
        {
            pack.Primary=next;pack.Joining=rest.First(m=>m!=next);pack.Members=rest;
            pack.Equity=shares.Where(e=>e.Owner!=uid).Select(e=>new SharedPackEquity {Owner=e.Owner,Value=e.Value}).ToList();
            foreach(string member in rest) sharedPackByMember[member]=pack;
        }
        // Beds remain owned world objects; only cross-pack assignments are released.
        foreach(var bed in bedsByPosition.Values.Where(b=>b.FoxId.Length>0))
            if(recordsById.TryGetValue(bed.FoxId,out var record) && !SamePack(bed.OwnerUid,record.OwnerUid))
            { ClearFoxHome(record.FoxId);bed.FoxId=string.Empty; }
        try { Save(); } catch { Load(); throw; }
        return true;
    }
}
