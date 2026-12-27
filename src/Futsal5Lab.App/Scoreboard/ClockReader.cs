#nullable enable
// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (c) 2026 Futsal5Lab contributors
using System;
using System.Collections.Generic;
using System.Linq;

namespace Futsal5Lab.App.Scoreboard;

/// Prototipo sin dependencias externas. Cada imagen RGB24 incluye 2 px de borde en los cuatro lados.
/// Los PTS se expresan en milisegundos de la línea temporal del vídeo, no en tiempo de reproducción.
public static class ClockReader
{
    public enum Confidence { Low, Medium, High }
    public sealed record Frame(int Ms, byte[] RGB) { public int Width { get; init; } public int Height { get; init; } }
    public sealed record Tick(double Ms, double Contrast, double Ratio)
    {
        public Confidence ConfidenceLevel => Ratio > 2 ? Confidence.High : Confidence.Medium;
    }
    public sealed record Reading(double FromMs, double UntilMs, int? RemainingSeconds,
                                 Confidence Level, double WorstCorrelation, bool Inferred);
    public sealed record Window(Reading[] Values, Confidence Level, double Correlation, double Margin);
    public sealed record Freeze(double FromMs, double UntilMs, double ExcessMs, bool Partial);

    static double Median(double[] a)
    {
        Array.Sort(a);
        return (a[(a.Length-1)/2]+a[a.Length/2])/2;
    }

    static void Check(IReadOnlyList<Frame> frames,int w,int h)
    {
        if(w<20 || h<10 || frames.Count<3)
            throw new ArgumentException("Recorte o secuencia insuficientes");
        int length=checked(w*h*3);
        for(int i=0;i<frames.Count;i++)
            if(frames[i].RGB.Length!=length || (i>0 && frames[i-1].Ms>=frames[i].Ms))
                throw new ArgumentException("RGB24 o PTS incorrecto");
    }

    // Desviación espacial de la intensidad o de su incremento. El desplazamiento uniforme se cancela.
    static double Std(byte[] a, byte[]? b, int width, int height, int left, int end)
    {
        double s=0,s2=0;
        int n=0;
        for(int y=3;y<height-3;y++)
        for(int x=left+2;x<end+2;x++)
        {
            int k=3*(y*width+x);
            int v=a[k]+a[k+1]+a[k+2];
            if(b!=null) v-=b[k]+b[k+1]+b[k+2];
            s+=v; s2+=v*v; n++;
        }
        return Math.Sqrt(Math.Max(0,s2/n-s*s/n/n))/3;
    }

    public static Tick[] Detect(IReadOnlyList<Frame> frames,int width,int height)
    {
        Check(frames,width,height);
        int w=width-4, leftEnd=(int)(.48*w);
        double norm=Math.Max(8,Median(frames.Select(f=>Std(f.RGB,null,width,height,0,leftEnd)).ToArray()));
        var peaks=new List<(int At,Tick Value)>();
        for(int j=1;j<frames.Count;j++)
        {
            var a=frames[j-1]; var b=frames[j];
            if(b.Ms-a.Ms>=210) continue;
            double noise=Std(a.RGB,b.RGB,width,height,0,leftEnd);
            double amp=Math.Max(Std(a.RGB,b.RGB,width,height,(int)(.52*w),w),
                                Std(a.RGB,b.RGB,width,height,(int)(.76*w),w));
            var tick=new Tick((a.Ms+(double)b.Ms)/2,amp/norm,amp/(2+noise));
            // Futsal5Lab: un cambio tenue pero claramente aislado en los segundos (Ratio>3) también cuenta (LED borroso, zona amplia)
            if((tick.Contrast<=.13 && (tick.Ratio<=3 || tick.Contrast<=.08)) || (tick.Ratio<=1.5 && tick.Contrast<=.52)) continue;
            if(peaks.Count>0 && a.Ms-peaks[^1].At<420) {
                if(tick.Contrast>peaks[^1].Value.Contrast) peaks[^1]=(a.Ms,tick);
            } else peaks.Add((a.Ms,tick));
        }
        var result=new List<Tick>();
        var shortRuns=new List<(int I,int J)>();
        for(int i=0,j;i<peaks.Count;i=j)
        {
            j=i+1;
            // Futsal5Lab: se admite un segundo sin detectar dentro del tramo (cifras que apenas cambian, p. ej. con desenfoque)
            while(j<peaks.Count && (Math.Abs(peaks[j].Value.Ms-peaks[j-1].Value.Ms-1000)<=215 || (Math.Abs(peaks[j].Value.Ms-peaks[j-1].Value.Ms-2000)<=215 && peaks[j].Value.Ratio>2 && peaks[j-1].Value.Ratio>2))) j++;
            int strong=0;
            for(int k=i;k<j;k++) if(peaks[k].Value.Ratio>2) strong++;
            if(j-i>=3 && strong>=Math.Max(2,.5*(j-i)))
                for(int k=i;k<j;k++) result.Add(peaks[k].Value);
            else if(j-i<=2) shortRuns.Add((i,j));
        }
        // Futsal5Lab: el reloj a veces corre solo 1 o 2 segundos entre dos paradas (saque y falta). Se aceptan esos cambios
        // si son tan marcados como los normales, solo en la zona de los segundos y la cifra queda cambiada (no es un destello).
        if(result.Count>=10)
        {
            double firstRegular=result[0].Ms;
            double typical=Median(result.Select(t=>t.Contrast).ToArray());
            int Near(double ms){ int best=0; for(int k=1;k<frames.Count;k++) if(Math.Abs(frames[k].Ms-ms)<Math.Abs(frames[best].Ms-ms)) best=k; return best; }
            foreach(var (i,j) in shortRuns)
            {
                bool ok=peaks[i].Value.Ms>firstRegular;   // antes del primer tramo normal el reloj aún no ha arrancado
                for(int k=i;k<j && ok;k++)
                {
                    var t=peaks[k].Value;
                    var before=frames[Near(t.Ms-400)]; var after=frames[Near(t.Ms+400)];
                    double kept=Math.Max(Std(before.RGB,after.RGB,width,height,(int)(.52*w),w),Std(before.RGB,after.RGB,width,height,(int)(.76*w),w))/norm;
                    double rest=Std(before.RGB,after.RGB,width,height,0,leftEnd)/norm;
                    ok=t.Ratio>2.5 && t.Contrast>=.6*typical && kept>=.6*typical && rest<.5*kept && Math.Abs(after.Ms-before.Ms-800)<=250;
                }
                if(ok) for(int k=i;k<j;k++) result.Add(peaks[k].Value);
            }
            result.Sort((x,y)=>x.Ms.CompareTo(y.Ms));
        }
        return result.ToArray();
    }

    /// <summary>
    /// Futsal5Lab: al arrancar una parte (20:00, reloj desde cero) los primeros cambios suelen ser tenues (20:00→19:59
    /// cambia todas las cifras) y se pierden: el reloj empezaría segundos tarde. Se busca hacia atrás, a 1 s exacto del primer
    /// cambio del tramo, un cambio que se mantiene, hasta llegar a 20:00→19:59 (cambian también los minutos). Solo tras una
    /// espera larga (comienzo de parte) y solo si se llega a ese cambio.
    /// </summary>
    public static Tick[] ExtendRunStarts(IReadOnlyList<Frame> frames,int width,int height,Tick[] ticks,int maxBack=5,int minGapMs=120000)
    {
        if(ticks.Length<3 || frames.Count<3) return ticks;
        Check(frames,width,height);
        int w=width-4, leftEnd=(int)(.48*w);
        double norm=Math.Max(8,Median(frames.Select(f=>Std(f.RGB,null,width,height,0,leftEnd)).ToArray()));
        var seen=ticks.Where(t=>t.Contrast>0).Select(t=>t.Contrast).ToArray();
        if(seen.Length==0) return ticks;
        double min=.5*Median(seen);
        double Amp(Frame a,Frame b)=>Math.Max(Std(a.RGB,b.RGB,width,height,(int)(.52*w),w),Std(a.RGB,b.RGB,width,height,(int)(.76*w),w))/norm;
        int Near(double ms){ int lo=0,hi=frames.Count-1; while(lo<hi){ int m=(lo+hi)/2; if(frames[m].Ms<ms) lo=m+1; else hi=m; } return lo; }
        double Minutes(double ms)=>Std(frames[Near(ms-400)].RGB,frames[Near(ms+400)].RGB,width,height,0,leftEnd)/norm;
        // usual: cuánto «cambian» los minutos en un cambio de segundo normal (ruido). Con cifras borrosas 20:00→19:59 cambia
        // casi lo mismo a los dos lados, así que también vale si los minutos cambian mucho más de lo habitual.
        bool MinuteChange(double ms,double usual=double.MaxValue/4)
        {
            double kept=Amp(frames[Near(ms-400)],frames[Near(ms+400)]), left=Minutes(ms);
            return kept>0 && (left>=1.5*kept || left>=.85*kept && left>=3*usual);
        }
        var added=new List<Tick>();
        for(int i=0;i<ticks.Length;i++)
        {
            bool runStart=i==0 || ticks[i].Ms-ticks[i-1].Ms>=minGapMs;
            if(!runStart || i+2>=ticks.Length || ticks[i+2].Ms-ticks[i].Ms>2400) continue;
            double at=ticks[i].Ms;
            if(MinuteChange(at)) continue;   // el tramo ya empieza en 20:00→19:59
            var chain=new List<Tick>();
            for(int k=0;k<maxBack;k++)
            {
                double c=at-1000;
                if(i>0 && c-ticks[i-1].Ms<700) break;
                // Pico de cambio en c±250 ms (pares seguidos de fotogramas)
                // Pico de cambio en c±250 ms; el resto de c±1 s da el ruido de fondo. Un cambio de un solo trazo (9→8) es
                // tenue, pero con el marcador quieto alrededor destaca igual.
                int best=-1; double bestAmp=0;
                var around=new List<double>();
                for(int f=Math.Max(1,Near(c-1000));f<frames.Count && frames[f].Ms<=c+1000;f++)
                {
                    if(frames[f].Ms-frames[f-1].Ms>=210) continue;
                    double v=Amp(frames[f-1],frames[f]);
                    if(Math.Abs(frames[f].Ms-c)<=250){ if(v>bestAmp){ bestAmp=v; best=f; } }
                    else around.Add(v);
                }
                double need=Math.Min(min,Math.Max(.05,5*(around.Count>0 ? Median(around.ToArray()) : min)));
                if(best<0 || bestAmp<need) break;
                double pm=(frames[best-1].Ms+(double)frames[best].Ms)/2;
                var before=frames[Near(pm-400)]; var after=frames[Near(pm+400)];
                if(before.Ms>=pm || after.Ms<=pm || Amp(before,after)<need) break;   // destello, no cambio de cifra
                chain.Add(new Tick(pm,bestAmp,0));
                at=pm;
                // Solo se aceptan si se llega a 20:00→19:59 (también cambian los minutos): si no, puede ser una reanudación
                // tras una parada, cuyo primer cambio llega a una fracción de segundo cualquiera, o un extracto a mitad de parte
                if(MinuteChange(pm,Minutes(ticks[i].Ms))){ added.AddRange(chain); break; }
            }
        }
        return added.Count==0 ? ticks : ticks.Concat(added).OrderBy(t=>t.Ms).ToArray();
    }

    // Candidatos para revisión, nunca insertar automáticamente en Project.Timers.
    public static IEnumerable<Freeze> Freezes(Tick[] ticks,double endMs)
    {
        if(ticks.Length==0) yield break;
        for(int j=0;j<=ticks.Length;j++)
        {
            double a=j==0?0:ticks[j-1].Ms, b=j==ticks.Length?endMs:ticks[j].Ms;
            if(b-a>=1600) yield return new Freeze(a,b,b-a-1000,j==0 || j==ticks.Length);
        }
    }

    static double[] Snapshot(IReadOnlyList<Frame> f,double lo,double hi,int size)
    {
        int start=0;
        while(start<f.Count && f[start].Ms<lo+180) start++;
        int end=start;
        while(end<f.Count && f[end].Ms<hi-180) end++;
        if(start==end)
        {
            start=0;
            for(int j=1;j<f.Count;j++)
                if(Math.Abs(f[j].Ms-(lo+hi)/2)<Math.Abs(f[start].Ms-(lo+hi)/2)) start=j;
            end=start+1;
        }
        var img=new double[size];
        var tmp=new double[end-start];
        for(int p=0;p<size;p++)
        {
            for(int j=start;j<end;j++) tmp[j-start]=f[j].RGB[3*p+1];
            img[p]=Median(tmp);
        }
        return img;
    }

    static readonly string[] Lit={"abcdef","bc","abdeg","abcdg","bcfg","acdfg","acdefg","abc","abcdefg","abcdfg"};
    static readonly double[] Centers={.108,.33,.67,.892};
    static readonly (double X,double Y,double Rx,double Ry)[] Bars={
        (0,-.39,.24,0),(.29,-.20,0,.15),(.29,.20,0,.15),(0,.39,.24,0),
        (-.29,.20,0,.15),(-.29,-.20,0,.15),(0,0,.24,0)};

    static void Normalize(double[] z)
    {
        double avg=z.Average(),sum=0;
        for(int i=0;i<z.Length;i++) { z[i]-=avg; sum+=z[i]*z[i]; }
        double norm=Math.Max(1e-8,Math.Sqrt(sum));
        for(int i=0;i<z.Length;i++) z[i]/=norm;
    }

    internal static double[,,] Scores(double[][] imgs,int stride,int x0,int y0,int w,int h)
    {
        var c=new double[imgs.Length,4,10];
        for(int k=0;k<4;k++)
        {
            var pixels=new List<int>();
            var profiles=new List<double[]>();
            for(int y=0;y<h;y++)
            for(int x=0;x<w;x++)
            {
                double u=((x+.5)/w-Centers[k])/.22, v=(y+.5)/h-.5;
                if(Math.Abs(u)>=.49) continue;
                pixels.Add((y+y0)*stride+x+x0);
                var profile=new double[7];
                for(int j=0;j<7;j++)
                {
                    var b=Bars[j];
                    double dx=Math.Max(0,Math.Abs(u-b.X)-b.Rx)/.165;
                    double dy=Math.Max(0,Math.Abs(v-b.Y)-b.Ry)/.102;
                    profile[j]=Math.Exp(-.5*(dx*dx+dy*dy));
                }
                profiles.Add(profile);
            }
            var observations=new double[imgs.Length][];
            for(int j=0;j<imgs.Length;j++)
            {
                observations[j]=pixels.Select(i=>imgs[j][i]).ToArray();
                Normalize(observations[j]);
            }
            var template=new double[pixels.Count];
            for(int d=0;d<10;d++)
            {
                for(int i=0;i<pixels.Count;i++)
                {
                    double v=0;
                    foreach(char ch in Lit[d]) v+=profiles[i][ch-'a'];
                    template[i]=Math.Min(v,1.3);
                }
                Normalize(template);
                for(int j=0;j<imgs.Length;j++)
                {
                    double s=0;
                    for(int i=0;i<pixels.Count;i++) s+=template[i]*observations[j][i];
                    c[j,k,d]=s;
                }
            }
        }
        return c;
    }

    static int Digit(int sec,int k) => k switch {
        0=>sec/600, 1=>sec/60%10, 2=>sec%60/10, _=>sec%10 };

    // Solo una ventana corta de una parte. El llamante debe separar cortes, huecos y reinicios.
    public static Window Read(IReadOnlyList<Frame> frames,int width,int height,Tick[] ticks,double endMs,int minS=0,int maxS=1200)
    {
        Check(frames,width,height);
        int n=ticks.Length+1;
        if(n<4 || n>40 || endMs<=ticks[^1].Ms) throw new ArgumentException("Se necesitan de 3 a 39 cambios válidos");
        var images=new double[n][];
        double[] edges=new double[n+1];
        edges[0]=frames[0].Ms; edges[n]=endMs;
        for(int j=0;j<n-1;j++) edges[j+1]=ticks[j].Ms;
        for(int j=0;j<n;j++)
        {
            double lo=edges[j],hi=Math.Min(frames[^1].Ms,edges[j+1]);
            if(hi<=lo) throw new ArgumentException("Cambios fuera de orden o de ventana");
            if(j==0) lo=Math.Max(lo,hi-950); else hi=Math.Min(hi,lo+950);
            images[j]=Snapshot(frames,lo,hi,width*height);
        }
        var best=Enumerable.Repeat(double.NegativeInfinity,Math.Max(1201,Math.Min(maxS,5999)+1)).ToArray();
        double[,,]? winning=null;
        double max=double.NegativeInfinity;
        int first=-1;
        for(int dx=-2;dx<=2;dx++)
        for(int dr=-2;dr<=2;dr++)
        for(int dy=-1;dy<=1;dy++)
        for(int db=-1;db<=1;db++)
        {
            int w=width-4+dr-dx,h=height-4+db-dy;
            if(w<16 || h<5) continue;
            var p=Scores(images,width,2+dx,2+dy,w,h);
            for(int s=Math.Max(n-1,minS);s<=Math.Min(maxS,5999);s++)
            {
                double cost=0;
                int terms=0;
                for(int j=0;j<n;j++)
                    for(int k=0;k<4;k++)
                    {
                        // Por debajo de 10:00 el marcador no enciende el cero de las decenas de minuto
                        if(k==0 && s-j<600) continue;
                        cost+=p[j,k,Digit(s-j,k)]; terms++;
                    }
                cost/=terms;
                best[s]=Math.Max(best[s],cost);
                if(cost>max) { max=cost; winning=p; first=s; }
            }
        }
        if(winning==null) throw new InvalidOperationException("No se encontró una geometría válida");
        double margin=max-best.Where((_,i)=>i!=first && !double.IsNegativeInfinity(best[i])).DefaultIfEmpty(max).Max();
        var level=max>=.70 && margin>=.03 ? Confidence.High :
                 (max>=.60 && margin>=.005 ? Confidence.Medium : Confidence.Low);
        var readings=new Reading[n];
        for(int j=0;j<n;j++)
        {
            double worst=1,gap=0;
            bool inferred=false;
            for(int k=0;k<4;k++)
            {
                if(k==0 && first-j<600) continue;
                int digit=Digit(first-j,k);
                double value=winning[j,k,digit];
                worst=Math.Min(worst,value);
                for(int d=0;d<10;d++)
                {
                    if(winning[j,k,d]>value) inferred=true;
                    gap=Math.Max(gap,winning[j,k,d]-value);
                }
            }
            var conf=level;
            if(worst<.3 || gap>.22) conf=Confidence.Low;
            else if(conf==Confidence.High && (worst<.55 || inferred)) conf=Confidence.Medium;
            readings[j]=new Reading(edges[j],edges[j+1],conf==Confidence.Low?null:first-j,conf,worst,inferred);
        }
        return new Window(readings,level,max,margin);
    }
}
