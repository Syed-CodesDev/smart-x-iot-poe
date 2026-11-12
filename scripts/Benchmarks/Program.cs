using System.Diagnostics;
using System.Text.Json;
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
Console.WriteLine(JsonSerializer.Serialize(new{runAt=DateTimeOffset.UtcNow,runtime=Environment.Version.ToString(),os=Environment.OSVersion.ToString(),trees,heaps,graphs,note="Single-process simulation measurements on this host; not a production SLA. Tree query timing is a 1000-run mean, not a p95."},new JsonSerializerOptions{WriteIndented=true}));
