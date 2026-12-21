#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;

namespace FeralKinshipCompanions;

internal static class NativeChunkCompatibility
{
    private static readonly Dictionary<Assembly, (bool Accepted, string Reason)> Results = new();
    private static readonly HashSet<Assembly> optimum = new();
    private static readonly HashSet<Assembly> stratum = new();
    internal static bool UsesStratum(Assembly native) { lock(Results) return stratum.Contains(native); }
    internal static bool UsesOptimum(Assembly native) { lock(Results) return optimum.Contains(native); }
    private static NativeChunkContractSnapshot? expected;
    internal static NativeChunkContractSnapshot Expected
    {
        get
        {
            if (expected != null) return expected;
            using Stream stream = typeof(NativeChunkCompatibility).Assembly.GetManifestResourceStream("FeralKinshipCompanions.NativeChunkContract1227.json") ?? throw new InvalidOperationException("Native compatibility profile is missing");
            return expected = JsonSerializer.Deserialize<NativeChunkContractSnapshot>(stream) ?? throw new InvalidOperationException("Native compatibility profile is invalid");
        }
    }
    private static readonly Lazy<NativeChunkContractSnapshot> Expected1223 = new(() =>
    {
        using Stream stream = typeof(NativeChunkCompatibility).Assembly.GetManifestResourceStream("FeralKinshipCompanions.NativeChunkContract1223.json") ?? throw new InvalidOperationException("Native 1.22.3 compatibility profile is missing");
        return JsonSerializer.Deserialize<NativeChunkContractSnapshot>(stream) ?? throw new InvalidOperationException("Native 1.22.3 compatibility profile is invalid");
    });

    private static readonly Lazy<NativeChunkContractSnapshot> Expected1228 = new(() =>
    {
        using Stream stream = typeof(NativeChunkCompatibility).Assembly.GetManifestResourceStream("FeralKinshipCompanions.NativeChunkContract1228.json") ?? throw new InvalidOperationException("Native 1.22.8 compatibility profile is missing");
        return JsonSerializer.Deserialize<NativeChunkContractSnapshot>(stream) ?? throw new InvalidOperationException("Native 1.22.8 compatibility profile is invalid");
    });

    internal static bool TryQualify(Assembly native, out string reason)
    {
        lock (Results)
        {
            if (Results.TryGetValue(native, out var prior)) { reason = prior.Reason; return prior.Accepted; }
            bool accepted;
            try {
                var actual=NativeChunkContractReader.Capture(native);
                var vanilla = actual.GameVersion switch
                {
                    "1.22.3" => Expected1223.Value,
                    "1.22.8" => Expected1228.Value,
                    _ => Expected // Compare also checks the exact version, including for 1.22.7.
                };
                accepted=NativeChunkContractReader.Compare(vanilla,actual,out reason);
                if(!accepted && native.GetType("Vintagestory.Server.ServerSystemLoadAndSaveGame")?.GetField("optimumSaveBatch",BindingFlags.NonPublic|BindingFlags.Instance)!=null) {
                    accepted=NativeOptimumCompatibility.TryQualify(native,actual,out reason);
                    if(accepted)optimum.Add(native);
                }
                if(!accepted && native.GetType("Vintagestory.Server.ServerSystemLoadAndSaveGame")?.GetField("stratumSaveBatch",BindingFlags.NonPublic|BindingFlags.Instance)!=null) {
                    accepted=NativeStratumCompatibility.TryQualify(native,actual,out reason);
                    if(accepted)stratum.Add(native);
                }
            }
            catch (Exception error) { accepted = false; reason = "Native contract inspection failed: " + error.GetType().Name + ": " + error.Message; }
            Results[native] = (accepted, reason); return accepted;
        }
    }
    internal static void Require(Assembly native)
    {
        if (!TryQualify(native, out string reason)) throw new InvalidOperationException(reason);
    }
    // Disk identity is evidence only. An unreadable/repacked native file cannot
    // turn a successful loaded-method compatibility result into a rejection.
    internal static string DescribeProvenance(Assembly native)
    {
        try { return "path=" + native.Location + " sha256=" + Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(native.Location))).ToLowerInvariant(); }
        catch (Exception error) { return "native file fingerprint unavailable: " + error.GetType().Name; }
    }
}
