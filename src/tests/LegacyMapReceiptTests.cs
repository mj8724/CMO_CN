using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;
using CMOShared;
using CMOLocalizerInstaller;

// Compile the two archived renderers separately, in the Historical namespace.
// The installer itself never loads an assembly from the installation being removed.
internal static class LegacyMapReceiptTests
{
    private static double Latitude(int y, int n)
    {
        return Math.Atan(Math.Sinh(Math.PI * (1.0 - 2.0 * y / n))) * 180.0 / Math.PI;
    }

    private static IEnumerable<string> Hosts(Historical.MapLabelTilePack pack, MapLabelIndex index)
    {
        var tiles = typeof(Historical.MapLabelTilePack).GetField("tiles", BindingFlags.Instance | BindingFlags.NonPublic);
        var hosts = new HashSet<string>(((System.Collections.IDictionary)tiles.GetValue(pack)).Keys.Cast<string>());
        // Both sides of an exact tile boundary qualify. Regions disappear above zoom 8.
        foreach (var place in index.Base)
        for (int z = 0; z <= (place.Rank == 1 ? 8 : 22); z++)
        {
            int n = 1 << z;
            int cx = (int)Math.Floor(MapLabelIndex.Left(place.Lon,z) / 256);
            int cy = (int)Math.Floor(MapLabelIndex.Top(place.Lat,z) / 256);
            for (int x = Math.Max(0,cx-1); x <= Math.Min(n-1,cx+1); x++)
            for (int y = Math.Max(0,cy-1); y <= Math.Min(n-1,cy+1); y++)
                if (place.Lon >= x/(double)n*360-180 && place.Lon <= (x+1)/(double)n*360-180 &&
                    place.Lat <= Latitude(y,n) && place.Lat >= Latitude(y+1,n))
                    hosts.Add(z+"/"+x+"/"+y);
        }
        return hosts.OrderBy(k => k, StringComparer.Ordinal);
    }

    private static void Write(string path, byte[] bytes)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        File.WriteAllBytes(path,bytes);
    }

    private static void Interrupted(string game, Func<string,byte[]> historical, bool retry)
    {
        string cache = MapLabelOriginalCache.DirectoryFor(game);
        Write(Path.Combine(game,"Command.exe.config"),Encoding.UTF8.GetBytes("<configuration><runtime /></configuration>"));
        string folder = Path.Combine(cache,"6/21");
        foreach (string y in new[] {"20","22","26"})
            Write(Path.Combine(folder,y+".png"),historical("6/21/"+y));
        // Use the filesystem's order. Read sharing permits hashing but blocks replacement.
        string[] tiles = Directory.GetFiles(folder,"*.png");
        byte[] original = { 3,2,1 };
        Write(Path.Combine(cache+".orig","6/21",Path.GetFileName(tiles[0])),original);
        byte[] first = File.ReadAllBytes(tiles[0]), last = File.ReadAllBytes(tiles[2]);
        string error;
        using (File.Open(tiles[1],FileMode.Open,FileAccess.Read,FileShare.Read))
        {
            if (InstallerCore.Install(game,delegate {},out error))
                throw new InvalidDataException("Locked tile allowed an upgrade");
        }
        if (File.ReadAllBytes(tiles[0]).SequenceEqual(first) || !File.ReadAllBytes(tiles[2]).SequenceEqual(last) ||
            !File.Exists(Path.Combine(game,"ChineseMapTiles.dat")))
            throw new InvalidDataException("Did not reach a partial DAT refresh: "+error);
        var index = MapLabelIndex.Load(game,Path.Combine(game,"CMOLocalizer.json"));
        string fingerprint;
        var saved = MapLabelOriginalCache.ReadCurrentReceipt(
            Path.Combine(cache,MapLabelOriginalCache.CurrentMarker),out fingerprint);
        if (saved == null || fingerprint == index.Fingerprint ||
            tiles.Any(t => saved["6/21/"+Path.GetFileName(t)] != MapLabelOriginalCache.FileSha(t)))
            throw new InvalidDataException("Partial receipt lost a tile or marked an interrupted refresh complete");
        if (retry)
        {
            if (MapLabelCache.Refresh(game,index,false) == 0 || MapLabelCache.Refresh(game,index,false) != 0)
                throw new InvalidDataException("Incomplete refresh was treated as finished");
        }
        string cold = Path.Combine(cache,"12/3635/1613.png");
        int candidates, drawn;
        Write(cold,MapLabelRenderer.RenderTileBytes(index,12,3635,1613,out candidates,out drawn));
        if (!InstallerCore.Uninstall(game,delegate {},out error)) throw new InvalidDataException(error);
        if (!File.ReadAllBytes(tiles[0]).SequenceEqual(original))
            throw new InvalidDataException("A rewritten tile survived failed migration and hid the backup");
        if (File.Exists(tiles[1]) || File.Exists(tiles[2]) || File.Exists(cold))
            throw new InvalidDataException("Uninstall left a legacy or current HTTP tile after interruption");
        Console.WriteLine("Interrupted upgrade passed, retry="+retry);
    }

    private static int Main(string[] args)
    {
        try { Run(args[0]); return 0; }
        catch (Exception e) { Console.Error.WriteLine(e.Message); return 1; }
    }

    private static void Run(string mode)
    {
        string game = Path.GetFullPath("game"), dictionary = Path.Combine(game,"CMOLocalizer.json");
        string dat = Path.Combine(game,"ChineseMapTiles.dat");
        var pack = Historical.MapLabelTilePack.Load(dat);
        var index = MapLabelIndex.Load(game,dictionary);
#if BEFORE_REGIONS
        var places = index.Base.Select(p => new Historical.MapLabelPlace {
            Name = p.Name, Lat = p.Lat, Lon = p.Lon, Level = p.Level
        }).ToList();
#else
        var places = Historical.MapLabelCatalog.LoadBasePlaces(game);
        places.AddRange(Historical.MapLabelRegions.LoadFromDictionary(dictionary));
        pack.IndexOverlayPlaces(places);
#endif
        Func<string,byte[]> historical = key => {
            int[] xyz = key.Split('/').Select(int.Parse).ToArray();
            int candidates, drawn;
            return Historical.MapLabelRenderer.RenderTileBytes(places,pack,xyz[0],xyz[1],xyz[2],out candidates,out drawn);
        };

        if (mode == "collect")
        {
            var hosts = Hosts(pack,index).ToArray();
            string[] rows = new string[hosts.Length];
            Parallel.For(0,hosts.Length,new ParallelOptions { MaxDegreeOfParallelism = 4 },i => {
                string key = hosts[i];
                int[] xyz = key.Split('/').Select(int.Parse).ToArray();
                int candidates, drawn;
                byte[] raw = MapLabelRenderer.RenderTileBytes(index,xyz[0],xyz[1],xyz[2],out candidates,out drawn);
                byte[] old = historical(key);
                if (!old.SequenceEqual(raw)) rows[i] = key + "\t" + MapLabelOriginalCache.Hash(old);
            });
            File.WriteAllLines("delta.tsv",rows.Where(r => r != null),new UTF8Encoding(false));
            Console.WriteLine("{0} hosts, {1} differing responses", hosts.Length, rows.Count(r => r != null));
            return;
        }

        CmoPaths.LocalDirOverride = Path.GetFullPath("local");
        CmoPaths.RoamingDirOverride = Path.GetFullPath("roaming");
        Write(Path.Combine(game,"Command.exe"),new byte[0]);
        if (mode == "interrupted" || mode == "retry")
        {
            Interrupted(game,historical,mode == "retry");
            return;
        }
        string cache = MapLabelOriginalCache.DirectoryFor(game);
        string keyA = "6/21/20", keyB = "12/3635/1613";
        string overlay = Path.Combine(cache,"10/184/401.png");
        Write(overlay,historical("10/184/401"));
        byte[] edited = historical("10/174/399");
        edited[edited.Length-1] ^= 1;
        string user = Path.Combine(cache,"10/174/399.png");
        string backed = Path.Combine(cache,keyA+".png"), cold = Path.Combine(cache,keyB+".png");
        byte[] original = {1,2,3};
        Write(user,edited);
        byte[] archived = historical(keyA);
        Write(backed,archived);
        Write(Path.Combine(cache+".orig",keyA+".png"),original);
        Write(cold,historical(keyB));
        if (mode == "modified") File.AppendAllText(dictionary," ");
        string error;
        if (!InstallerCore.Uninstall(game,delegate {},out error)) throw new InvalidDataException(error);
        if (!File.ReadAllBytes(user).SequenceEqual(edited) || File.Exists(dat))
            throw new InvalidDataException("Legacy uninstall changed a player file or left the DAT");
        if (mode == "modified")
        {
            if (!File.Exists(cold) || !File.ReadAllBytes(backed).SequenceEqual(archived) ||
                !File.ReadAllBytes(Path.Combine(cache+".orig",keyA+".png")).SequenceEqual(original))
                throw new InvalidDataException("Legacy receipt applied with a mismatched dictionary");
            Console.WriteLine("Unverified input preserved");
            return;
        }
        if (File.Exists(overlay)) throw new InvalidDataException("Unrecorded overlay survived");
        if (File.Exists(cold)) throw new InvalidDataException("Unrecorded tile survived: "+keyB);
        if (!File.ReadAllBytes(backed).SequenceEqual(original)) throw new InvalidDataException("Failed to restore "+keyA);
        Console.WriteLine("Direct legacy uninstall passed");
    }
}
