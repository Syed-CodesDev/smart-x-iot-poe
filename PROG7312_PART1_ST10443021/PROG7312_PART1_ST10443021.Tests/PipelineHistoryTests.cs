using PROG7312_PART1_ST10443021.Collections;
using PROG7312_PART1_ST10443021.Models;
using PROG7312_PART1_ST10443021.Services;
using Xunit;
namespace PROG7312_PART1_ST10443021.Tests;
public sealed class PipelineHistoryTests
{
    private static TelemetryIngestRequest Packet(float? value=55)=>new("A","Greenhouse",SensorCategory.Environmental,"SoilMoisture","%",TelemetryValueType.Float,value,null,null,DateTimeOffset.Parse("2026-11-11T12:00:00Z"));
    private static (TelemetryPipeline Pipeline,TelemetryHistoryService History,TelemetryRingBuffer<TelemetryPacket<float>> Buffer) Create(int capacity=100)
    {
        var history=new TelemetryHistoryService();var buffer=new TelemetryRingBuffer<TelemetryPacket<float>>(10);
        return (new(buffer,new(10),new(10),new(capacity),new(),new(),new(),history),history,buffer);
    }
    [Fact]
    public void InvalidTypedValue_DoesNotMutateBuffersOrHistory()
    {
        var s=Create();Assert.False(s.Pipeline.Ingest(Packet(null)).Accepted);
        Assert.False(s.Pipeline.Ingest(Packet(float.NaN)).Accepted);
        Assert.False(s.Pipeline.Ingest(Packet() with { IntValue=1 }).Accepted);
        Assert.Empty(s.Buffer.GetSnapshot(10));Assert.Equal(0,s.History.Count);
    }
    [Fact]
    public void FullQueue_RejectionDoesNotWriteRecentBuffer()
    {
        var s=Create(1);Assert.True(s.Pipeline.Ingest(Packet()).Accepted);
        Assert.False(s.Pipeline.Ingest(Packet(60)).Accepted);Assert.Single(s.Buffer.GetSnapshot(10));
        s.Pipeline.Drain(10);Assert.Equal(1,s.History.Count);
    }
    [Fact]
    public void FIFO_ArchivesOriginalTimestamp_OnlyWhenProcessed()
    {
        var s=Create();s.Pipeline.Ingest(Packet());Assert.Equal(0,s.History.Count);
        s.Pipeline.ProcessNext();var at=Packet().TimestampUtc!.Value;
        Assert.Single(s.History.Query("A",at,at,10).Items);
    }
    [Fact]
    public void CriticalBypass_ArchivesImmediately_WithoutFifoDrain()
    {
        var s=Create();var result=s.Pipeline.Ingest(Packet(10));
        Assert.Equal("CriticalBypass",result.Route);Assert.Equal(1,s.History.Count);
        Assert.Null(s.Pipeline.ProcessNext());Assert.Equal(1,s.History.Count);
    }
}
