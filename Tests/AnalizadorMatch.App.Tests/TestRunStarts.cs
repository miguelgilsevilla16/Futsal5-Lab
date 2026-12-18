using System.Collections.Generic;
using System.Linq;
using AnalizadorMatch.App.Scoreboard;
using NUnit.Framework;

namespace AnalizadorMatch.App.Tests
{
	public class TestRunStarts
	{
		const int W = 44, H = 20;   // con 2 px de borde

		// Reloj sintético: la derecha (segundos) cambia de dibujo cada segundo desde startMs; la izquierda (minutos) solo en el
		// primer cambio, como 20:00→19:59.
		static List<ClockReader.Frame> Clip (int startMs, int endMs)
		{
			var list = new List<ClockReader.Frame> ();
			for (int ms = 0; ms < 12000; ms += 100) {
				int sec = ms < startMs ? 0 : (System.Math.Min (ms, endMs) - startMs) / 1000;
				var rgb = new byte [W * H * 3];
				for (int y = 0; y < H; y++)
					for (int x = 0; x < W; x++) {
						bool on = x < W / 2 ? (x / 3 + y / 3 + (sec > 0 ? 1 : 0)) % 2 == 0 : ((x * 7 + y * 3 + sec * 5) % 11) < 5;
						rgb [3 * (y * W + x)] = rgb [3 * (y * W + x) + 1] = rgb [3 * (y * W + x) + 2] = (byte)(on ? (x < W / 2 ? 200 : 120) : 40);
					}
				list.Add (new ClockReader.Frame (ms, rgb) { Width = W, Height = H });
			}
			return list;
		}

		[Test]
		public void RecoversTheMissedFirstSecondsOfAPeriod ()
		{
			var frames = Clip (2000, 99999);   // cambios en 3000, 4000, 5000...
			// El detector solo vio desde 6000 (los tres primeros cambios, perdidos)
			var late = ClockReader.Detect (frames, W, H).Where (t => t.Ms > 5600).ToArray ();
			Assert.That (late.Length, Is.GreaterThanOrEqualTo (3));
			var fixedTicks = ClockReader.ExtendRunStarts (frames, W, H, late);
			Assert.That (fixedTicks [0].Ms, Is.InRange (2800, 3200), "vuelve hasta el primer cambio");
			Assert.That (fixedTicks.Length, Is.EqualTo (late.Length + 3));
		}

		[Test]
		public void DoesNotInventSecondsBeforeAStoppedClock ()
		{
			var frames = Clip (5000, 99999);   // reloj parado hasta 5000: primer cambio en 6000
			var ticks = ClockReader.Detect (frames, W, H);
			Assert.That (ticks [0].Ms, Is.InRange (5800, 6200));
			Assert.That (ClockReader.ExtendRunStarts (frames, W, H, ticks).Length, Is.EqualTo (ticks.Length));
		}
	}
}
