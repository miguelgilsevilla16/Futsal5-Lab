using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using AnalizadorMatch.Core.Store;
using AnalizadorMatch.App.ViewModels;
using AnalizadorMatch.App.Scoreboard;
namespace Tests.App;
public class TestDecimas
{
    public static byte[] ReadFixture()
    {
        string path=Environment.GetEnvironmentVariable("AM_LAST_RGB");
        if(!string.IsNullOrEmpty(path)) return File.ReadAllBytes(path);
        string file=Path.Combine(AppContext.BaseDirectory,"muestra.rgb.gz");
        if(!File.Exists(file)) Assert.Ignore("Falta muestra.rgb.gz o AM_LAST_RGB");
        using var stream=File.OpenRead(file);
        using var gzip=new System.IO.Compression.GZipStream(stream,System.IO.Compression.CompressionMode.Decompress);
        using var output=new MemoryStream();
        gzip.CopyTo(output);
        return output.ToArray();
    }

    [TestCase(0,8,7,22,8)]
    [TestCase(1,8,7,22,8)]
    [TestCase(2,8,7,22,8)]
    [TestCase(0,8,6,22,10)]
    public void Real(int phase,int x,int y,int w,int h)
    {
        var data=ReadFixture();
        var frames=new List<ClockReader.Frame>();
        int fw=w+4,fh=h+4;
        for(int i=phase;i<data.Length/(36*20*3);i+=3) {
            var bytes=new byte[fw*fh*3];
            for(int k=0;k<fh;k++)
                Buffer.BlockCopy(data,((i*20+y-2+k)*36+x-2)*3,bytes,k*fw*3,fw*3);
            frames.Add(new ClockReader.Frame((int)Math.Round(i*1000.0/30),bytes){Width=fw,Height=fh});
        }
        var real=ClockReader.Detect(frames,fw,fh);
        TestContext.WriteLine("Ticks iniciales "+string.Join(" ",real.Where(x=>x.Ms<70000).Select(x=>x.Ms)));
        var minutes=new List<LastMinuteTrack>(); var periods=ScoreboardDetector.Periods(real,frames,fw,fh,minutes);
        TestContext.WriteLine("PERIODS "+string.Join(",",minutes.Select(m=>$"{m.MinuteMs} | {m.ClipInitialSeconds} | {m.Runs.Count}")));
        Assert.That(minutes.Count,Is.EqualTo(1));
        var track=minutes[0];
#if CLOCK_STANDALONE
        var baseline=Anterior.LastMinute(frames,fw,fh,track.MinuteMs,60);
        TestContext.WriteLine($"Anterior: {baseline.Count} cambios, último en {baseline.LastOrDefault()?.Ms} ms");
#endif
        Assert.That(periods.Ticks.Length,Is.EqualTo(75));
        Assert.That(track.ClipInitialSeconds,Is.EqualTo(75));
        Assert.That(track.Anchors,Is.GreaterThanOrEqualTo(4));
        Assert.That(track.RemainingMs(65000),Is.EqualTo(58200).Within(150));
        Assert.That(track.RemainingMs(80000),Is.EqualTo(54100).Within(150));
        Assert.That(track.RemainingMs(120000),Is.EqualTo(47900).Within(150));
        Assert.That(track.RemainingMs(200000),Is.EqualTo(41100).Within(150));
        Assert.That(track.RemainingMs(260000),Is.EqualTo(17600).Within(200));
        Assert.That(track.RemainingMs(275000),Is.EqualTo(2300).Within(500));
        Assert.That(track.Runs.Last().EndMs,Is.EqualTo(277600).Within(200));
        Assert.That(track.Runs.Sum(r=>r.EndMs-r.StartMs),Is.EqualTo(60000));
        Assert.That(track.RemainingMs(410000),Is.Zero);
        if(phase==0 && h==8) {
            var gap=frames.Where(f=>f.Ms<79000 || f.Ms>83000).ToList();
            Assert.That(TenthsDetector.Analyze(gap,fw,fh,track.MinuteMs,0).Runs,Is.Empty);
            var cut=frames.Where(f=>f.Ms<=277300).ToList();
            Assert.That(TenthsDetector.Analyze(cut,fw,fh,track.MinuteMs,0).Runs,Is.Empty);
        }
        TestContext.WriteLine("Anclas "+track.Anchors+" "+string.Join(" ",track.Runs.Select(r=>$"{r.StartMs}-{r.EndMs}")));
        foreach(int t in new[]{65000,80000,120000,200000,260000,275000,277600,280000,310000,410000})
            TestContext.WriteLine($"{t} {track.RemainingMs(t)}");
        Assert.That(track.Runs.Count,Is.EqualTo(7));
    }

    public sealed class Capture : ICropSource
    {
        readonly byte[] data;
        public Capture(byte[] rgb) { data=rgb; }
        public void Dispose() {}
        public SkiaSharp.SKBitmap GetFrame(int ms) => throw new NotSupportedException();
        public IEnumerable<ClockReader.Frame> Clock(int left,int top,int width,int height,int videoWidth,int videoHeight,int startMs,int endMs,int stepMs)
        {
            int fw=width+4,fh=height+4;
            for(int i=0;i<data.Length/(36*20*3);i+=3) {
                int ms=i/3*100;
                if(ms<startMs || ms>=endMs) continue;
                var bytes=new byte[fw*fh*3];
                for(int k=0;k<fh;k++)
                    Buffer.BlockCopy(data,((i*20+top-284-2+k)*36+left-162-2)*3,bytes,k*fw*3,fw*3);
                yield return new ClockReader.Frame(ms,bytes){Width=fw,Height=fh};
            }
        }
    }

    [Test, NonParallelizable]
    public void ScanAndSeek()
    {
        var data=ReadFixture();
        var info=new ScoreboardInfo { X=170.0/1274, Y=290.0/720, W=22.0/1274, H=8.0/720, Manual=true };
        var minutes=new List<LastMinuteTrack>();
        var trace=ScoreboardDetector.Log;
        ScoreboardDetector.Log=s=>TestContext.WriteLine(s);
        try {
            var n=ScoreboardDetector.ScanClockNative(()=>new Capture(data),true,info,1274,720,420166,3,null,default,minutes);
            info.StartMs=n.StartMs; info.PeriodStarts=n.Starts;
            info.Ticks=n.Ticks.Select(t=>(int)Math.Round(t.Ms)).ToList();
            info.LastMinutes=minutes;
        } finally {ScoreboardDetector.Log=trace;}
        Assert.That(minutes.Count,Is.EqualTo(1));
        Assert.That(info.PeriodStarts.Count,Is.EqualTo(1));
        Assert.That(minutes[0].Runs.Count,Is.EqualTo(7));
        Assert.That(info.Ticks.Count,Is.EqualTo(75));
        Assert.That(info.Ticks[^1],Is.InRange(277400,278000));
        var project=new Project { Scoreboard=info };
        int pos=0;
        var vm=new MatchClockViewModel(project,()=>pos,()=>{});
        foreach(var (where,expected) in new (int,string)[]{
            (30000,"1:15"),(62500,"1:00"),(65000,"58.2"),(80000,"54.1"),(120000,"47.9"),
            (200000,"41.1"),(260000,"17.7"),(275000,"02.7"),(280000,"00.0"),
            (301000,"00.0"),(410000,"00.0"),(120000,"47.9"),(63000,"1:00"),(63300,"59.9")}) {
            pos=where;vm.Update();
            TestContext.WriteLine($"posición {pos}, {vm.Clock}");
            if(expected.Contains(':')) Assert.That(vm.Clock.TrimStart('0'),Is.EqualTo(expected),where.ToString());
            else Assert.That(vm.Clock,Is.EqualTo(expected),where.ToString());
        }
    }

    static LastMinuteTrack Example(int start=0) => new LastMinuteTrack {
        PeriodStartMs=start,MinuteMs=start+10000,
        Runs=new List<ClockRun>{
            new ClockRun{StartMs=start+11000,EndMs=start+14000},
            new ClockRun{StartMs=start+21000,EndMs=start+78000}
        }
    };

    [Test]
    public void BoundariesSeeksAndSecondPeriod()
    {
        var m=Example();
        var info=new ScoreboardInfo{LastMinutes=new List<LastMinuteTrack>{m,Example(1800000)}};
        foreach(var (pos,text) in new (int,string)[]{
            (11100,"59.9"),(11200,"59.8"),(14000,"57.0"),(20000,"57.0"),(21000,"57.0"),
            (77999,"00.1"),(78000,"00.0"),(77100,"00.9"),(61000,"17.0"),(180000,"00.0"),
            (21100,"56.9"),(11100,"59.9")}) {
            Assert.That(MatchClockViewModel.DisplayTime(info,0,pos,1140000),Is.EqualTo(text));
            Assert.That(MatchClockViewModel.DisplayTime(info,1800000,1800000+pos,1140000),Is.EqualTo(text));
        }
        Assert.That(MatchClockViewModel.DisplayTime(info,0,11099,1140000),Does.EndWith("1:00"));
        var ticks=TenthsDetector.Ticks(m);
        Assert.That(ticks.Count,Is.EqualTo(60));
        Assert.That(ticks[^1].Ms,Is.EqualTo(78000));
        Assert.That(ticks.All(t=>t.Ms<=14000||t.Ms>21000),Is.True);
    }
    [Test]
    public void RejectsOverlapsAndTruncatedTracks()
    {
        var m=Example();
        m.Runs[1].StartMs=13000;
        Assert.That(m.RemainingMs(23000),Is.Null);
        m.Runs.Clear();
        var info=new ScoreboardInfo{LastMinutes=new List<LastMinuteTrack>{m}};
        Assert.That(MatchClockViewModel.DisplayTime(info,0,12000,1140000),Is.EqualTo("--.-"));
        Assert.That(TenthsDetector.Ticks(m),Is.Empty);
    }
    [Test]
    public void FlatAndNoSignalDoNotCreateAPeriod()
    {
        var frames=Enumerable.Range(0,800).Select(i=>new ClockReader.Frame(i*100,new byte[26*12*3])).ToList();
        Assert.That(TenthsDetector.Analyze(frames,26,12,1000,0).Runs,Is.Empty);
        Assert.That(ScoreboardDetector.LastMinute(frames,26,12,1000,60),Is.Empty);
    }

    [Test]
    public void FullPeriodWithRealTailAndSyntheticPrefix()
    {
        var data=ReadFixture();
        const int offset=2300000;
        var frames=new Capture(data).Clock(170,290,22,10,1274,720,0,420166,100)
            .Select(f=>f with { Ms=f.Ms+offset }).ToList();
        var tail=ClockReader.Detect(frames,26,14);
        var head=Enumerable.Range(1,1125).Select(i=>new ClockReader.Tick(1000*i,1,1));
        var minutes=new List<LastMinuteTrack>();
        var pr=ScoreboardDetector.Periods(head.Concat(tail).ToArray(),frames,26,14,minutes);
        Assert.That(pr.Starts.Count,Is.EqualTo(1));
        Assert.That(minutes.Count,Is.EqualTo(1));
        Assert.That(minutes[0].ClipInitialSeconds,Is.Null);
        Assert.That(pr.Ticks.Length,Is.EqualTo(1200));
        Assert.That(pr.Ticks[1139].Ms,Is.EqualTo(offset+62250).Within(100));
        Assert.That(pr.Ticks[^1].Ms,Is.EqualTo(offset+277700).Within(150));
        Assert.That(minutes[0].RemainingMs(offset+120000),Is.EqualTo(47900));
        Assert.That(minutes[0].RemainingMs(offset+410000),Is.EqualTo(0));
    }
}
