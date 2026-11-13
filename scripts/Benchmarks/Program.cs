using System.Diagnostics;
using System.Text.Json;
using System.Runtime.InteropServices;
using PROG7312_PART1_ST10443021.Collections;
using PROG7312_PART1_ST10443021.Services;
var trees=new List<object>();
foreach(int n in new[]{1000,10000,100000})
{
 var tree=new AvlTree<int,int>();for(int i=0;i<n;i++)tree.Insert(i,i);
 var sw=Stopwatch.StartNew();int visited=0,count=0;
 for(int j=0;j<1000;j++){var r=tree.Range(n/2,n/2+9,100);visited=r.Visited;count=r.Items.Count;}
 sw.Stop();trees.Add(new{entries=n,height=tree.Height,balanced=tree.IsBalanced(),returned=count,visited,meanQueryMicroseconds=sw.Elapsed.TotalMicroseconds/1000});
}
// Custom heap against the framework PriorityQueue: same workload, same priorities.
var heaps=new List<object>();
foreach(int n in new[]{10000,100000,500000})
{
 var rng=new Random(7312);var keys=Enumerable.Range(0,n).Select(_=>rng.Next()).ToArray();
 var sw=Stopwatch.StartNew();var mine=new MinHeap<int,int>();foreach(var k in keys)mine.Enqueue(k,k);long sumMine=0;while(mine.TryDequeue(out var e,out _))sumMine+=e;sw.Stop();var customMs=sw.Elapsed.TotalMilliseconds;
 sw.Restart();var fw=new PriorityQueue<int,int>();foreach(var k in keys)fw.Enqueue(k,k);long sumFw=0;while(fw.TryDequeue(out var e,out _))sumFw+=e;sw.Stop();
 heaps.Add(new{entries=n,customHeapMs=customMs,frameworkPriorityQueueMs=sw.Elapsed.TotalMilliseconds,sameResult=sumMine==sumFw});
}
var graphs=new List<object>();
foreach(int n in new[]{100,1000,2000})
{
 var service=new MeshService(new(),new());var sw=Stopwatch.StartNew();service.Seed(new(n,100));sw.Stop();var seedMs=sw.Elapsed.TotalMilliseconds;
 var result=service.Snapshot("02:00:00:00:00:02");
 graphs.Add(new{sensorNodes=n,vertices=result.Nodes.Count,edges=result.Edges.Count,mstEdges=result.Forest.Edges.Count,components=result.Forest.Components,criticalRelays=result.CriticalRelays.Count,computeMs=result.ElapsedMs,seedMs});
}
// Host metadata and atomic JSON output follow Microsoft (2026t; 2026u).
string cpu = Environment.GetEnvironmentVariable("PROCESSOR_IDENTIFIER") ?? "Not exposed";
long? visibleMemoryBytes = null;
if (OperatingSystem.IsLinux())
{
    cpu = File.ReadLines("/proc/cpuinfo").FirstOrDefault(x => x.StartsWith("model name"))?.Split(':', 2)[1].Trim() ?? cpu;
    var memory = File.ReadLines("/proc/meminfo").FirstOrDefault(x => x.StartsWith("MemTotal:"));
    if (memory is not null) visibleMemoryBytes = long.Parse(memory.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)[1]) * 1024;
}
var report = new
{
    runAt = DateTimeOffset.UtcNow,
    runtime = Environment.Version.ToString(),
    os = RuntimeInformation.OSDescription,
    architecture = RuntimeInformation.ProcessArchitecture.ToString(),
    cpu,
    logicalProcessors = Environment.ProcessorCount,
    visibleMemoryBytes,
    gcAvailableMemoryBytes = GC.GetGCMemoryInfo().TotalAvailableMemoryBytes,
    trees, heaps, graphs,
    note = "One process invocation. Each heap/graph row is a single measurement; each AVL row averages 1,000 queries in that invocation. No repeat-run statistics or production SLA. Memory is the OS-visible host figure, not a guaranteed process allocation."
};
string json = JsonSerializer.Serialize(report, new JsonSerializerOptions { WriteIndented = true });
if (args.Length > 1) throw new ArgumentException("Usage: Benchmarks [output.json]");
if (args.Length == 1)
{
    string destination = Path.GetFullPath(args[0]);
    Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
    string temporary = destination + ".tmp";
    File.WriteAllText(temporary, json + Environment.NewLine);
    using var parsed = JsonDocument.Parse(File.ReadAllText(temporary));
    File.Move(temporary, destination, overwrite: true);
}
else Console.WriteLine(json);
