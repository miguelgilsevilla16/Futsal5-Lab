// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (c) 2026 AnalizadorMatch contributors
using System;
using System.Collections.Generic;
using System.Linq;
using AnalizadorMatch.Core.Store;

namespace AnalizadorMatch.App.Scoreboard;

/// <summary>Recortes RGB24 con dos píxeles de borde. Tiempos de vídeo, no reloj de pared.</summary>
public static class TenthsDetector
{
    readonly record struct Burst(int First, int Last);
    readonly record struct Box(int X, int Y, int Width, int Height);

    static double Energy(byte[] a, byte[] b, int width, int height, int left, int right)
    {
        double sum=0;
        int n=0;
        for(int y=2;y<height-2;y++)
            for(int x=left;x<right;x++)
                for(int c=0;c<3;c++) {
                    int i=(y*width+x)*3+c;
                    int d=a[i]-b[i];
                    sum+=d*d;
                    n++;
                }
        return Math.Sqrt(sum/Math.Max(n,1));
    }

    // Los LED pueden repetir un fotograma o saltar una décima. Se agrupan por PTS.
    static IEnumerable<Burst> Bursts(List<ClockReader.Frame> f,int w,int h,int from)
    {
        int a=2+(int)(.56*(w-4)), b=2+(int)Math.Ceiling(.78*(w-4));
        int side=2+(int)(.80*(w-4));
        var active=new List<int>();
        for(int i=1;i<f.Count;i++) {
            if(f[i].Ms<=from) continue;
            if(f[i].Ms-from>1200000) break;
            var old=f[i-1].RGB; var now=f[i].RGB;
            double power=Energy(now,old,w,h,a,b);
            double noise=Energy(now,old,w,h,side,w-2);
            if(power>8 && (power>1.3*noise || power>24)) active.Add(i);
        }
        for(int i=0,j;i<active.Count;i=j) {
            j=i+1;
            while(j<active.Count && f[active[j]].Ms-f[active[j-1]].Ms<=320) j++;
            int lo=i,hi=j-1;
            // Una alteración aislada en el borde de una ráfaga no alarga el tramo.
            if(hi-lo<3) continue;
            if(f[active[lo+1]].Ms-f[active[lo]].Ms>250) lo++;
            if(f[active[hi]].Ms-f[active[hi-1]].Ms>185) hi--;
            int first=active[lo],last=active[hi];
            if(hi-lo>=3 && f[last].Ms-f[first].Ms<=(hi-lo)*180)
                yield return new Burst(first,last);
        }
    }

    static double[] Green(ClockReader.Frame frame)
    {
        var g=new double[frame.RGB.Length/3];
        for(int i=0;i<g.Length;i++) g[i]=frame.RGB[i*3+1];
        return g;
    }

    // SS.d ocupa las tres primeras celdas, no las cuatro de MM:SS.
    static double Score(double[,,] p,int i,int tenths) =>
        (p[i,0,tenths/100]+p[i,1,tenths/10%10]+p[i,2,tenths%10])/3;

    static Box? Calibrate(List<ClockReader.Frame> f,int w,int h,Burst first)
    {
        int n=Math.Min(26,first.Last-first.First+1);
        if(n<6) return null;
        var imgs=f.GetRange(first.First,n).Select(Green).ToArray();
        double best=.58;
        Box? result=null;
        for(int left=0;left<=4;left++)
        for(int right=w-4;right<=w;right++)
        for(int top=0;top<=4;top++)
        for(int bottom=h-4;bottom<=h;bottom++) {
            if(right-left<16 || bottom-top<5) continue;
            var p=ClockReader.Scores(imgs,w,left,top,right-left,bottom-top);
            double total=0;
            for(int k=0;k<n;k++) {
                int t=599-(int)Math.Round((f[first.First+k].Ms-f[first.First].Ms)/100.0);
                if(t<0) return null;
                total+=Score(p,k,t);
            }
            if(total/n>best) {
                best=total/n;
                result=new Box(left,top,right-left,bottom-top);
            }
        }
        return result;
    }

    // Detecta la transición por aspecto y cadencia, independientemente de los 1140 ticks.
    // Comprueba las tres cifras "1:00" anteriores y la trayectoria 59.9, 59.8...
    internal static int? FindTransition(List<ClockReader.Frame> f,int w,int h,int from,int until)
    {
        if(w<20 || h<10 || f.Count<3) return null;
        int attempts=0;
        foreach(var run in Bursts(f,w,h,from)) {
            if(f[run.First].Ms>until || attempts>=8) break;
            if(run.Last-run.First<5 || run.First<4) continue;
            attempts++;
            var box=Calibrate(f,w,h,run);
            if(box is not Box r) continue;
            var images=f.GetRange(run.First-4,3).Select(Green).ToArray();
            var scores=ClockReader.Scores(images,w,r.X,r.Y,r.Width,r.Height);
            double sum=0;
            for(int i=0;i<images.Length;i++)
                sum+=(scores[i,1,1]+scores[i,2,0]+scores[i,3,0])/3;
            if(sum/images.Length>=.58) return f[run.First].Ms;
        }
        return null;
    }

    // Observación después del último cambio. Una alternativa solo se acepta si gana
    // con margen. No se fuerza el cero por el mero hecho de que cese el movimiento.
    static int? Anchor(List<ClockReader.Frame> f,int width,Box box,int last,int expected)
    {
        var stable=new List<double[]>();
        for(int i=last;i<f.Count && f[i].Ms-f[last].Ms<=500;i++)
            if(f[i].Ms-f[last].Ms>=100) stable.Add(Green(f[i]));
        if(stable.Count<2) return null;
        var p=ClockReader.Scores(stable.ToArray(),width,box.X,box.Y,box.Width,box.Height);
        int value=-1;
        double best=-2,second=-2;
        for(int candidate=Math.Max(0,expected-4);candidate<=Math.Min(599,expected+4);candidate++) {
            double score=0;
            for(int i=0;i<stable.Count;i++) score+=Score(p,i,candidate);
            score/=stable.Count;
            if(score>best) { second=best; best=score; value=candidate; }
            else second=Math.Max(second,score);
        }
        if(best<.56 || best-second<.012) return null;
        if(value==0) {
            // Si el recuento ya iba retrasado el 0 puede ser el único candidato.
            // Verificar las tres celdas, incluso contra décimas fuera del radio.
            for(int k=0;k<3;k++) {
                double zero=0,rival=-2;
                for(int d=0;d<10;d++) {
                    double mean=0;
                    for(int i=0;i<stable.Count;i++) mean+=p[i,k,d];
                    mean/=stable.Count;
                    if(d==0) zero=mean;
                    else rival=Math.Max(rival,mean);
                }
                if(zero<.36 || zero+.025<rival) return null;
            }
        }
        return value;
    }

    // Filtra oclusiones o una ráfaga del descanso que imite la cadencia.
    // Una décima repetida o perdida no invalida todo el tramo.
    static bool Compatible(List<ClockReader.Frame> f,int width,Box box,Burst run,int start,int remaining)
    {
        int step=Math.Max(1,(run.Last-run.First)/24);
        var samples=new List<double[]>();
        var values=new List<int>();
        for(int i=run.First;i<=run.Last;i+=step) {
            samples.Add(Green(f[i]));
            values.Add(Math.Clamp((int)Math.Round((remaining-(f[i].Ms-start))/100.0),0,599));
        }
        var p=ClockReader.Scores(samples.ToArray(),width,box.X,box.Y,box.Width,box.Height);
        int good=0;
        for(int i=0;i<values.Count;i++) {
            double best=-2;
            for(int v=Math.Max(0,values[i]-2);v<=Math.Min(599,values[i]+2);v++)
                best=Math.Max(best,Score(p,i,v));
            if(best>=.50) good++;
        }
        return good>=values.Count*.58;
    }

    public static LastMinuteTrack Analyze(List<ClockReader.Frame> f,int w,int h,int minuteMs,
                                          int periodStartMs,bool requireDigits=true)
    {
        LastMinuteTrack Empty() => new() { MinuteMs=minuteMs,PeriodStartMs=periodStartMs };
        var track=Empty();
        if(w<20 || h<10 || minuteMs<periodStartMs || f.Count<3) return track;
        for(int i=0;i<f.Count;i++)
            if(f[i].RGB?.Length!=3L*w*h || (i>0 && f[i].Ms<=f[i-1].Ms)) return track;
        Box? box=null;
        int used=0,previous=minuteMs;
        int cursor=f.FindIndex(fr=>fr.Ms>=minuteMs);
        if(cursor<0 || f[cursor].Ms-minuteMs>250) return track;
        foreach(var run in Bursts(f,w,h,minuteMs)) {
            int start=Math.Max(previous,f[run.First].Ms-100);
            int end=f[run.Last].Ms;
            if(end<=start) continue;
            while(cursor<run.Last) {
                if(f[cursor+1].Ms-f[cursor].Ms>250) return Empty();
                cursor++;
            }
            if(requireDigits && box==null) {
                box=Calibrate(f,w,h,run);
                if(box==null) return Empty();
            }
            if(box is Box geometry && !Compatible(f,w,geometry,run,start,60000-used))
                return Empty();
            int measured=end-start;
            int left=60000-used-measured;
            int? anchor=box is Box rect ? Anchor(f,w,rect,run.Last,(int)Math.Round(left/100.0)) : null;
            if(requireDigits && left < -450) return Empty();
            if(anchor.HasValue) {
                int adjusted=60000-used-anchor.Value*100;
                if(adjusted<=0 || Math.Abs(adjusted-measured)>450) return Empty();
                end=start+adjusted;
                track.Anchors++;
            } else if(!requireDigits) end=Math.Min(end,start+60000-used);
            else if(left<=0) return Empty();
            track.Runs.Add(new ClockRun { StartMs=start, EndMs=end });
            used+=end-start;
            previous=end;
            if(used==60000) return track;
        }
        return Empty();
    }

    // Mantiene los 60 ticks de compatibilidad. El último se reserva para el cero físico.
    public static List<ClockReader.Tick> Ticks(LastMinuteTrack track)
    {
        var result=new List<ClockReader.Tick>();
        if(track.RemainingMs(int.MaxValue)!=0) return result;
        int played=0;
        foreach(var r in track.Runs) {
            int after=played+(r.EndMs-r.StartMs);
            while(result.Count<60) {
                int target=result.Count==59 ? 60000 : result.Count*1000+100;
                if(target>after) break;
                result.Add(new ClockReader.Tick(r.StartMs+(target-played),0,0));
                if(result.Count==60) break;
            }
            played=after;
        }
        return result;
    }
}
