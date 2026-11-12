using PROG7312_PART1_ST10443021.Collections;
using PROG7312_PART1_ST10443021.Services;
using PROG7312_PART1_ST10443021.Models;
using Xunit;
namespace PROG7312_PART1_ST10443021.Tests;

public sealed class TopologyTests
{
    [Theory]
    [InlineData(3,2,1)] [InlineData(1,2,3)] [InlineData(3,1,2)] [InlineData(1,3,2)]
    public void Avl_AllRotationCases(int a,int b,int c)
    {
        var t=new AvlTree<int,int>(); foreach(var k in new[]{a,b,c}) t.Insert(k,k);
        Assert.True(t.IsBalanced()); Assert.Equal(2,t.Height);
        Assert.Equal(new[]{1,2,3},t.Range(0,4,10).Items);
    }
    [Fact]
    public void Avl_100000OrderedInserts_PrunesNarrowRange()
    {
        var t=new AvlTree<int,int>(); for(int i=0;i<100000;i++) t.Insert(i,i);
        Assert.True(t.IsBalanced()); Assert.InRange(t.Height,1,24);
        var r=t.Range(50000,50009,100);
        Assert.Equal(Enumerable.Range(50000,10),r.Items); Assert.InRange(r.Visited,10,60);
    }
    [Fact]
    public void Avl_RandomInsertAndDelete_MatchesSortedReference()
    {
        var rng=new Random(7312); var t=new AvlTree<int,int>();var expected=new SortedSet<int>();
        for(int i=0;i<15000;i++)
        {
            int k=rng.Next(3000); if(i%3==0){t.Remove(k);expected.Remove(k);}else{t.Insert(k,k);expected.Add(k);}
            if(i%100==0){Assert.True(t.IsBalanced());Assert.Equal(expected.Count,t.Count);}
        }
        Assert.Equal(expected,t.Range(int.MinValue,int.MaxValue,10000).Items);
        foreach(int k in expected.ToArray()) t.Remove(k);
        Assert.Equal(0,t.Count); Assert.True(t.IsBalanced());
    }
    [Fact]
    public void History_DuplicateTimesAndCursor_NoMissingOrRepeatedRows()
    {
        var s=new TelemetryHistoryService(); var at=DateTimeOffset.UtcNow;
        for(int i=0;i<250;i++) s.Add("A","Moisture",i.ToString(),i,"%",at);
        s.Add("B","Moisture","9",9,"%",at);
        var a=s.Query("a",at,at,100); var b=s.Query("A",at,at,100,null,long.Parse(a.NextTicks!),a.NextSequence);
        var c=s.Query("A",at,at,100,null,long.Parse(b.NextTicks!),b.NextSequence);
        Assert.True(a.HasMore);Assert.True(b.HasMore);Assert.False(c.HasMore);
        Assert.Equal(250,a.Items.Concat(b.Items).Concat(c.Items).Select(x=>x.Sequence).Distinct().Count());
        Assert.Equal(250,a.SensorEntries);
    }
    [Fact]
    public void History_UTCEquivalentBounds_AndMetricIsolation()
    {
        var s=new TelemetryHistoryService(); var at=DateTimeOffset.Parse("2026-11-11T14:00:00+02:00");
        s.Add("A","M","1",1,"%",at);s.Add("A","W","2",2,"W",at.AddMinutes(1));
        var r=s.Query("A",at.ToUniversalTime(),at.ToUniversalTime(),100,"M");
        Assert.Single(r.Items); Assert.Empty(s.Query("missing",at,at,10).Items);
        Assert.Empty(s.Query("A",at.AddDays(1),at.AddDays(2),10).Items);
    }
    [Fact]
    public void History_CapacityEvictsThroughBalancedDeletion()
    {
        var s=new TelemetryHistoryService();var at=DateTimeOffset.UtcNow;
        for(int i=0;i<TelemetryHistoryService.Capacity+2;i++) s.Add("A","M",i.ToString(),i,"",at.AddTicks(i));
        Assert.Equal(TelemetryHistoryService.Capacity,s.Count);
        Assert.Empty(s.Query("A",at,at.AddTicks(1),10).Items);
        Assert.Equal("2",Assert.Single(s.Query("A",at.AddTicks(2),at.AddTicks(2),10).Items).ValueDisplay);
    }
    private static MeshNode[] Nodes()=>new[]{new MeshNode("G","Gateway","Farm",true),new("A","Relay","Farm"),new("B","Sensor","Farm"),new("C","Backup","Farm")};
    private static MeshEdge[] Edges()=>new[]{new MeshEdge("G","A",1),new("A","B",1),new("G","C",2),new("C","B",2),new("G","B",9)};
    [Fact]
    public void Prim_KnownMst_AndRoute()
    {
        var g=new MeshGraph(Nodes(),Edges());var f=g.MinimumSpanningForest();
        Assert.Equal(4,f.TotalCost);Assert.Equal(3,f.Edges.Count);Assert.Equal(1,f.Components);
        var r=g.ShortestRoute("B","G");Assert.Equal(new[]{"B","A","G"},r.Path);Assert.Equal(2,r.Cost);
        Assert.Equal(4,g.Traverse("g").Connected.Count);
    }
    [Fact]
    public void NodeFailure_Reroutes_AndRestorationRecovers()
    {
        var failed=new MeshGraph(Nodes(),Edges(),new[]{"a"});var r=failed.ShortestRoute("B","G");
        Assert.Equal(new[]{"B","C","G"},r.Path);Assert.Equal(4,r.Cost);
        Assert.DoesNotContain(failed.MinimumSpanningForest().Edges,e=>e.From=="A"||e.To=="A");
        Assert.Equal(2,new MeshGraph(Nodes(),Edges()).ShortestRoute("B","G").Cost);
    }
    [Fact]
    public void Partitions_AreExplicit_AndGatewayFailureBlocksRoutes()
    {
        var g=new MeshGraph(Nodes(),new[]{new MeshEdge("G","A",1)});var t=g.Traverse("G");
        Assert.Equal(2,t.Unreachable.Count);Assert.Equal(3,g.MinimumSpanningForest().Components);
        Assert.False(g.ShortestRoute("B","G").Reachable);
        var offline=new MeshGraph(Nodes(),Edges(),new[]{"G"});Assert.Empty(offline.Traverse("G").Connected);
        Assert.False(offline.ShortestRoute("B","G").Reachable);
    }
    [Fact]
    public void PrimAndDijkstra_OptimiseDifferentObjectives()
    {
        var g=new MeshGraph(Nodes().Take(3),new[]{new MeshEdge("G","A",2),new("A","B",2),new("G","B",3)});
        var forest=g.MinimumSpanningForest();Assert.Equal(4,forest.TotalCost);
        Assert.Equal(3,g.ShortestRoute("B","G").Cost);Assert.Equal(4,g.BackboneRoute("B","G",forest).Cost);
    }
    [Fact]
    public void Graph_RejectsInvalidCost_AndHandlesEmptyOrSelfRoute()
    {
        Assert.Throws<ArgumentException>(()=>new MeshGraph(Nodes(),new[]{new MeshEdge("G","A",double.NaN)}));
        var g=new MeshGraph(Nodes(),Edges());Assert.Equal(0,g.ShortestRoute("G","g").Cost);
        var empty=new MeshGraph(Array.Empty<MeshNode>(),Array.Empty<MeshEdge>());
        Assert.Equal(0,empty.MinimumSpanningForest().Components);Assert.False(empty.ShortestRoute("X","G").Reachable);
    }
    [Fact]
    public void Service_2000Sensors_200000HistoricalReadings()
    {
        var registry=new DeviceRegistryService();var history=new TelemetryHistoryService();var service=new MeshService(registry,history);
        service.Seed(new(2000,100));var s=service.Snapshot("02:00:00:00:00:64");
        Assert.Equal(2001,s.Nodes.Count);Assert.Equal(2000,s.Forest.Edges.Count);
        Assert.Equal(200000,history.Count);Assert.True(s.Route!.Reachable);
        var mac="02:00:00:00:00:01"; registry.ReportDisconnect(mac);
        Assert.Contains(mac,service.Snapshot().Traversal.Down);
        registry.ReportReconnect(mac);Assert.DoesNotContain(mac,service.Snapshot().Traversal.Down);
    }
    [Fact]
    public void NewRegisteredSensor_IsVisibleAndIsolatedUntilLinked()
    {
        var registry=new DeviceRegistryService();var service=new MeshService(registry,new());
        registry.EnsureDevice("NEW","Farm",SensorCategory.Environmental);
        Assert.Contains("NEW",service.Snapshot().Traversal.Unreachable);
        service.SetLink(new("NEW",MeshService.GatewayId,2));Assert.True(service.Snapshot("NEW").Route!.Reachable);
        service.RemoveLink("NEW",MeshService.GatewayId);Assert.False(service.Snapshot("NEW").Route!.Reachable);
        Assert.Throws<ArgumentException>(()=>service.SetLink(new("NEW","NEW",1)));
        Assert.Throws<ArgumentException>(()=>service.Seed(new(2000,2000)));
    }
}
