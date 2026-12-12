using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Reflection;
using System.Text;
using CMOShared;
using CMOLocalizerInstaller;

internal static class MapLabelMigrationTests
{
    private const string Existing = "6/23/37";
    private const string OnDemand = "7/27/57";
    private const string Empty = "22/0/0";
    private const string EmptyWithBackup = "22/1/0";

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidDataException(message);
    }

    private static void Write(string path, byte[] bytes)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        File.WriteAllBytes(path, bytes);
    }

    private static void Install(string game)
    {
        string error;
        Check(InstallerCore.Install(game, delegate(string _) {}, out error), "Installer: " + error);
        var manifest = InstallManifest.Read(game);
        Check(manifest != null && manifest.Files.Count == 2 &&
              manifest.Files.ContainsKey("CMOLocalizer.dll") && manifest.Files.ContainsKey("CMOLocalizer.json") &&
              InstallManifest.Verify(game,out error) == ManifestState.Ok, "R88 two-file manifest");
    }

    private static void Remove(string game)
    {
        string error;
        Check(InstallerCore.Uninstall(game, delegate(string _) {}, out error), "Uninstall: " + error);
        InstallManifest.Clear(game);
    }

    private static Dictionary<string,byte[]> ColdHttp(string game, string engine)
    {
        var manager = Assembly.LoadFrom(engine).GetType("CMOLocalizer.CustomAppDomainManager",true);
        const BindingFlags flags = BindingFlags.Static | BindingFlags.NonPublic;
        manager.GetField("logPath",flags).SetValue(null,Path.Combine(game,"test-engine.log"));
        manager.GetMethod("StartLocalTileServer",flags).Invoke(null,new object[]{ game });
        var listener = (TcpListener)manager.GetField("tileListener",flags).GetValue(null);
        Check(listener != null, "No production tile listener");
        try
        {
            var address = (IPEndPoint)listener.LocalEndpoint;
            Check(IPAddress.IsLoopback(address.Address), "Expected a loopback server");
            string[] keys = { Existing, OnDemand, Empty, EmptyWithBackup };
            var response = new Dictionary<string,byte[]>();
            using (var http = new WebClient())
            {
                http.Proxy = null;
                foreach (string key in keys)
                {
                    response[key] = http.DownloadData("http://127.0.0.1:" + address.Port + "/MapTiles/Labels/" + key + ".png");
                    Check(response[key].Length > 8 && response[key][0] == 137 && http.ResponseHeaders["Content-Type"] == "image/png", key);
                }
            }
            foreach (string key in new[] { Empty, EmptyWithBackup })
            using (var stream = new MemoryStream(response[key]))
            using (var image = new Bitmap(stream))
            {
                Check(image.Width == 256 && image.Height == 256, "Expected a full tile");
                for (int y = 0; y < image.Height; y++)
                    for (int x = 0; x < image.Width; x++)
                        if (image.GetPixel(x,y).A != 0) throw new InvalidDataException(key + " has visible ink");
            }
            return response;
        }
        finally { listener.Stop(); }
    }

    // A real CMOTIL01 record with one PNG exercises a manual old install with no installation manifest.
    private static void OldMap(string game, string cache, byte[] image)
    {
        byte[] payload;
        using (var buffer = new MemoryStream())
        {
            using (var w = new BinaryWriter(buffer,Encoding.UTF8,true))
            {
                w.Write(1); w.Write(6); w.Write(23); w.Write(37); w.Write(1); w.Write(image.Length); w.Write(image);
            }
            payload = buffer.ToArray();
        }
        string hash = MapLabelOriginalCache.Hash(payload).ToLowerInvariant();
        using (var w = new BinaryWriter(File.Create(Path.Combine(game,"ChineseMapTiles.dat"))))
        {
            w.Write(Encoding.ASCII.GetBytes("CMOTIL01")); w.Write(hash); w.Write(payload);
        }
        Write(Path.Combine(cache,MapLabelOriginalCache.OldTilesMarker),Encoding.ASCII.GetBytes(hash+"\n"));
        string entries = new string('A',64)+"\n"+Existing+"\t"+MapLabelOriginalCache.Hash(image)+"\n";
        Write(Path.Combine(cache,MapLabelOriginalCache.OldRenderMarker),
              Encoding.UTF8.GetBytes(MapLabelOriginalCache.Hash(Encoding.UTF8.GetBytes(entries))+"\n"+entries));
    }

    // Run this test assembly as a stand-in for Command.exe before the engine is installed.
    private static void WithGameRunning(string game, Action test)
    {
        string exe = Path.Combine(game,"Command.exe");
        Directory.CreateDirectory(game);
        File.Copy(Assembly.GetExecutingAssembly().Location,exe,true);
        var start = new ProcessStartInfo(exe,"--wait") {
            UseShellExecute=false, CreateNoWindow=true, RedirectStandardInput=true, RedirectStandardOutput=true
        };
        using (var process = Process.Start(start))
        {
            try
            {
                Check(process.StandardOutput.ReadLine()=="ready","Test game did not start");
                test();
                Check(!process.HasExited,"The installer terminated the running game");
            }
            finally
            {
                process.StandardInput.Close();
                Check(process.WaitForExit(10000),"Test game did not exit");
            }
        }
    }

    private static void CheckLiveUpgrade(string folder, string game, string cache)
    {
        string tile = Path.Combine(cache,"6/21/20.png");
        string dictionary = Path.Combine(game,"CMOLocalizer.json");
        string receipt = Path.Combine(cache,MapLabelOriginalCache.CurrentMarker);
        // A player's existing PNG may exactly match a response from an empty R88 index.
        int candidates,drawn;
        byte[] original = MapLabelRenderer.RenderTileBytes(MapLabelIndex.Load(game,dictionary),6,21,20,out candidates,out drawn);
        Write(tile,original);
        WithGameRunning(game,delegate {
            Install(game);
            Check(MapLabelOriginalCache.FileSha(Path.Combine(cache+".orig","6/21/20.png"))==MapLabelOriginalCache.Hash(original),
                  "A fresh install mistook a player's PNG for an old rendered tile");
            File.AppendAllText(dictionary," ");
            string[] paths = { dictionary, Path.Combine(game,"CMOLocalizer.dll"), Path.Combine(game,"Command.exe.config"),
                               CmoPaths.ManifestPath(game), tile, receipt };
            var before = Array.ConvertAll(paths,MapLabelOriginalCache.FileSha);
            string error;
            bool changed = false;
            Action<string> change = delegate { changed = true; };
            Check(!InstallerCore.Install(game,change,out error) && error.Contains("游戏"),
                  "A running R88 installation without a DAT allowed an upgrade");
            Check(!InstallerCore.Uninstall(game,change,out error) && error.Contains("游戏"),
                  "A running R88 installation without a DAT allowed an uninstall");
            Check(InstallerCore.IsGameRunning(game) && !InstallerCore.CloseGame(game,0),
                  "A close request with no time to exit should leave the test game running");
            Check(!changed,"A blocked operation changed settings");
            for (int i=0;i<paths.Length;i++)
                Check(MapLabelOriginalCache.FileSha(paths[i])==before[i],"A blocked operation changed "+paths[i]);
        });
        WithGameRunning(Path.Combine(folder,"other"),delegate {
            Check(!InstallerCore.IsGameRunning(game),"Another game folder blocked the target");
            Install(game);
            Remove(game);
        });
        Check(MapLabelOriginalCache.FileSha(tile)==MapLabelOriginalCache.Hash(original),
              "Retry after closing the target game did not restore the original");
        File.Delete(tile);
    }

    private static void CheckInterruptedR88Upgrade(string game, byte[] blank)
    {
        string cache = MapLabelOriginalCache.DirectoryFor(game), dictionary = Path.Combine(game,"CMOLocalizer.json");
        string tile = Path.Combine(cache,"6/21/20.png");
        byte[] original = {1,2,3};
        Write(Path.Combine(game,"Command.exe"),new byte[0]);
        Write(Path.Combine(game,"Command.exe.config"),Encoding.UTF8.GetBytes("<configuration><runtime /></configuration>"));
        foreach (string set in new[]{"Cities","Synoptic"})
            Write(Path.Combine(game,"WW","PlacenameSets",set,"0000_0000.wwp"),new byte[4]);
        Install(game);

        // Recreate the upstream R88 inputs with the original WWP and places, before reviewed_map.
        string upgraded = MapLabelOriginalCache.FileSha(dictionary);
        string text = File.ReadAllText(dictionary);
        int start = text.IndexOf("\"reviewed_map\"",StringComparison.Ordinal);
        Check(start>=0,"Missing reviewed_map");
        text = text.Insert(start+1,"ignored_");
        Check(ReviewedMapReader.ReadSection(text)==null,"The R88 fixture still has a reviewed_map");
        File.WriteAllText(dictionary,text);
        Check(InstallManifest.Write(game,"4.3.1","R88",InstallManifest.HashEngineFiles(game)) &&
              !File.Exists(Path.Combine(game,"ChineseMapTiles.dat")) &&
              !File.Exists(Path.Combine(cache,MapLabelOriginalCache.CurrentMarker)) &&
              !File.Exists(Path.Combine(cache,MapLabelOriginalCache.OldRenderMarker)),"Expected R88 without DAT or receipts");
        int candidates,drawn;
        byte[] old = MapLabelRenderer.RenderTileBytes(MapLabelIndex.Load(game,dictionary),6,21,20,out candidates,out drawn);
        Check(drawn==0 && MapLabelOriginalCache.Hash(old)==MapLabelOriginalCache.Hash(blank),"Expected a transparent R88 response");
        Write(Path.Combine(cache+".orig","6/21/20.png"),original);
        Write(tile,old);
        string error;
        using (File.Open(tile,FileMode.Open,FileAccess.Read,FileShare.Read))
            Check(!InstallerCore.Install(game,delegate {},out error),"A locked R88 tile allowed an upgrade");
        Check(MapLabelOriginalCache.FileSha(dictionary)==upgraded && MapLabelOriginalCache.FileSha(tile)==MapLabelOriginalCache.Hash(old),
              "Expected a replaced dictionary and an untouched old PNG");
        MapLabelRenderer.RenderTileBytes(MapLabelIndex.Load(game,dictionary),6,21,20,out candidates,out drawn);
        Check(drawn>0,"Expected the upgraded dictionary to add a label at 6/21/20");
        Remove(game);
        Check(MapLabelOriginalCache.FileSha(tile)==MapLabelOriginalCache.Hash(original),
              "Failed no-DAT upgrade left the old transparent R88 tile over its English backup");
    }

    private static void CheckDamagedDictionary(string game, byte[] response)
    {
        string cache = MapLabelOriginalCache.DirectoryFor(game);
        string tile = Path.Combine(cache,Existing+".png"), unknown = Path.Combine(cache,Empty+".png");
        string config = Path.Combine(game,"Command.exe.config"), dictionary = Path.Combine(game,"CMOLocalizer.json");
        string engine = Path.Combine(game,"CMOLocalizer.dll");
        byte[] original = {1,2,3}, settings = Encoding.UTF8.GetBytes("<configuration><runtime /></configuration>");
        Write(Path.Combine(game,"Command.exe"),new byte[0]);
        Write(config,settings);
        Write(tile,original);
        Install(game);
        Check(MapLabelOriginalCache.FileSha(tile)!=MapLabelOriginalCache.Hash(original),"No managed write to restore");
        Write(unknown,response);
        string text = File.ReadAllText(dictionary);
        int section = text.IndexOf("\"reviewed_map\"",StringComparison.Ordinal);
        Check(section>=0,"Missing reviewed_map");
        File.WriteAllText(dictionary,text.Substring(0,text.IndexOf('{',section)+1));

        // Reading the PNG for ownership is allowed, replacing it with its backup is not.
        using (File.Open(tile,FileMode.Open,FileAccess.Read,FileShare.Read))
        {
            string error;
            Check(!InstallerCore.Uninstall(game,delegate {},out error) && !String.IsNullOrEmpty(error),
                  "An actual cache restore failure was ignored");
            Check(File.Exists(engine) && File.Exists(Path.Combine(cache,MapLabelOriginalCache.CurrentMarker)),
                  "Failed restore removed the engine or its cache receipt");
        }
        Remove(game);
        Check(MapLabelOriginalCache.FileSha(tile)==MapLabelOriginalCache.Hash(original),"Receipted backup was not restored");
        Check(MapLabelOriginalCache.FileSha(unknown)==MapLabelOriginalCache.Hash(response),"An unverified PNG changed");
        Check(MapLabelOriginalCache.FileSha(config)==MapLabelOriginalCache.Hash(settings) &&
              !File.Exists(engine) && !File.Exists(dictionary),"A truncated dictionary prevented uninstall");
    }

    private static void Run(string folder)
    {
        string game = Path.Combine(folder,"game"), cache = MapLabelOriginalCache.DirectoryFor(game), orig = cache+".orig";
        CmoPaths.LocalDirOverride=Path.Combine(folder,"user-local");
        CmoPaths.RoamingDirOverride=Path.Combine(folder,"user-roaming");
        Write(Path.Combine(game,"Command.exe.config"),Encoding.UTF8.GetBytes("<configuration><runtime /></configuration>"));
        foreach(string set in new[]{"Cities","Synoptic"})
            Write(Path.Combine(game,"WW","PlacenameSets",set,"0000_0000.wwp"),new byte[4]);
        CheckLiveUpgrade(folder,game,cache);
        Install(game);
        var images = ColdHttp(game,Path.Combine(folder,"engine","CMOLocalizer.dll"));
        Check(!Directory.Exists(cache) || Directory.GetFiles(cache,"*.png",SearchOption.AllDirectories).Length==0,"Cold HTTP prefilled disk cache");
        Remove(game);
        CheckInterruptedR88Upgrade(Path.Combine(folder,"nodat"),images[Empty]);
        CheckDamagedDictionary(Path.Combine(folder,"damaged"),images[Empty]);

        string tile = Path.Combine(cache,Existing+".png"), original = Path.Combine(orig,Existing+".png");
        string onDemand = Path.Combine(cache,OnDemand+".png"), user = Path.Combine(cache,"10/10/10.png");
        byte[] before={1,2,3}, userImage={7,8,9};
        string editedKey = "10/819/453.png";
        string edited = Path.Combine(cache,editedKey), editedOriginal = Path.Combine(orig,editedKey);
        string screenshot = Path.Combine(cache,"screenshot.png"), nestedScreenshot = Path.Combine(cache,"custom","screenshot.png");
        Write(original,before); Write(tile,images[OnDemand]); OldMap(game,cache,images[OnDemand]);
        Write(editedOriginal,before); Write(edited,before);
        string empty = Path.Combine(cache,Empty+".png"), backed = Path.Combine(cache,EmptyWithBackup+".png");
        Write(Path.Combine(orig,EmptyWithBackup+".png"),before);
        string recordedOffline = Path.Combine(cache,"30/0/0.png");
        Write(recordedOffline,before);
        Write(Path.Combine(orig,"30/0/0.png"),before);
        Write(screenshot,userImage); Write(nestedScreenshot,userImage);
        Directory.CreateDirectory(Path.Combine(orig,"original-empty"));
        Install(game);
        Check(!File.Exists(Path.Combine(game,"ChineseMapTiles.dat")) &&
              !File.Exists(Path.Combine(cache,MapLabelOriginalCache.OldTilesMarker)) &&
              !File.Exists(Path.Combine(cache,MapLabelOriginalCache.OldRenderMarker)), "Old PR artifacts remain");
        Check(MapLabelOriginalCache.FileSha(tile)==MapLabelOriginalCache.Hash(images[Existing]),"Installer cache differs from cold HTTP");
        DateTime stamp=File.GetLastWriteTimeUtc(tile);
        byte[] corrupt=(byte[])images[Existing].Clone(); corrupt[corrupt.Length/2]^=0xff;
        File.WriteAllBytes(tile,corrupt); File.SetLastWriteTimeUtc(tile,stamp);
        var index=MapLabelIndex.Load(game,Path.Combine(game,"CMOLocalizer.json"));
        Check(MapLabelCache.Refresh(game,index,false)==1 && MapLabelOriginalCache.FileSha(tile)==MapLabelOriginalCache.Hash(images[Existing]),
              "Same-length, same-time corruption survived");
        Check(MapLabelCache.Refresh(game,index,false)==0,"Repeated refresh wrote unchanged PNG bytes");
        Check(MapLabelOriginalCache.FileSha(recordedOffline)!=MapLabelOriginalCache.Hash(before),
              "The offline tile was never refreshed");
        // Simulate World Wind filling previously missing entries after the last receipt.
        Write(onDemand,images[OnDemand]); Write(user,userImage); Write(edited,userImage);
        Write(empty,images[Empty]); Write(backed,images[EmptyWithBackup]);
        string offline = Path.Combine(cache,"23/0/0.png"), custom = Path.Combine(cache,"22/+1/0.png");
        Write(offline,images[Empty]); Write(custom,images[Empty]);
        Directory.CreateDirectory(Path.Combine(cache,"user-empty"));
        Remove(game);
        Check(MapLabelOriginalCache.FileSha(tile)==MapLabelOriginalCache.Hash(before),"Original cached tile was not restored");
        Check(!File.Exists(onDemand),"A matching on-demand HTTP tile remained");
        Check(MapLabelOriginalCache.FileSha(backed)==MapLabelOriginalCache.Hash(before),
              "An unrecorded transparent HTTP tile hid the original after uninstall");
        Check(!File.Exists(empty),"An unrecorded transparent HTTP tile survived uninstall");
        Check(MapLabelOriginalCache.FileSha(recordedOffline)==MapLabelOriginalCache.Hash(before),
              "A receipted offline tile was not restored");
        Check(File.Exists(offline) && File.Exists(custom) &&
              MapLabelOriginalCache.FileSha(offline)==MapLabelOriginalCache.Hash(images[Empty]) &&
              MapLabelOriginalCache.FileSha(custom)==MapLabelOriginalCache.Hash(images[Empty]),
              "A transparent PNG outside the HTTP address space was removed");
        Check(MapLabelOriginalCache.FileSha(edited)==MapLabelOriginalCache.Hash(userImage) &&
              MapLabelOriginalCache.FileSha(editedOriginal)==MapLabelOriginalCache.Hash(before),
              "A player's edit or its original backup was lost");
        Check(MapLabelOriginalCache.FileSha(screenshot)==MapLabelOriginalCache.Hash(userImage) &&
              MapLabelOriginalCache.FileSha(nestedScreenshot)==MapLabelOriginalCache.Hash(userImage),
              "A player screenshot changed");
        Check(MapLabelOriginalCache.FileSha(user)==MapLabelOriginalCache.Hash(userImage) &&
              Directory.Exists(Path.Combine(cache,"original-empty")) && Directory.Exists(Path.Combine(cache,"user-empty")),
              "Uninstall removed untracked player files or empty directories");
    }

    private static int Main(string[] args)
    {
        if (args[0]=="--wait") { Console.WriteLine("ready"); Console.ReadLine(); return 0; }
        try { Run(args[0]); Console.WriteLine("R88 install, running game guards, real cold HTTP, old DAT migration and cache ownership passed."); return 0; }
        catch(Exception e) { Console.Error.WriteLine(e); return 1; }
    }
}
