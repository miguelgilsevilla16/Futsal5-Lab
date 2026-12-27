using System.Collections.Generic;
using System.Linq;
using Futsal5Lab.App.Scoreboard;
using Futsal5Lab.App.ViewModels;
using Futsal5Lab.Core.Store;
using NUnit.Framework;

namespace Tests.App
{
	public class TestClockCorrection
	{
		// Caso clip A: parada que termina en 127,66 s y el reloj vuelve a contar en 2:05 (125,7 s)
		[Test]
		public void AddsTheMissedSecondsUpToTheMarkedResume ()
		{
			var ticks = new List<int> { 68963, 127663, 128663, 129663 };
			var expected = new List<int> { 68963, 125663, 126663, 127663, 128663, 129663 };
			Assert.That (ClockCorrection.FixResume (ticks, 125700), Is.EqualTo (expected));
		}

		[Test]
		public void DoesNothingOutsideAStop ()
		{
			var ticks = new List<int> { 1000, 2000, 3000, 4000 };
			Assert.That (ClockCorrection.FixResume (ticks, 2500), Is.EqualTo (ticks));
		}

		[Test]
		public void DoesNothingBeforeTheFirstTick ()
		{
			var ticks = new List<int> { 5000, 6000 };
			Assert.That (ClockCorrection.FixResume (ticks, 1000), Is.EqualTo (ticks));
		}

		[Test]
		public void IgnoresResumeMarksTooCloseToTheTicksAroundIt ()
		{
			var ticks = new List<int> { 68963, 127663 };
			Assert.That (ClockCorrection.FixResume (ticks, 127500), Is.EqualTo (ticks));
		}

		// El comando «Reanuda aquí» aplica la corrección sobre los ticks del proyecto
		[Test]
		public void ResumeHereCommandCorrectsTheProjectTicks ()
		{
			var project = new Project ();
			project.Scoreboard = new ScoreboardInfo { Ticks = new List<int> { 68963, 127663, 128663, 129663 } };
			var vm = new MatchClockViewModel (project, () => 125700, () => { });
			vm.ResumeHereCommand.Execute (null);
			Assert.That (project.Scoreboard.Ticks, Is.EqualTo (new List<int> { 68963, 125663, 126663, 127663, 128663, 129663 }));
		}

		[Test]
		public void OneSecondButtonsShiftTheClockFromThisPointOn ()
		{
			var project = new Project ();
			project.Scoreboard = new ScoreboardInfo { StartMs = 10000, Ticks = new List<int> { 10000, 11000, 12000 } };
			int now = 11500, saves = 0;
			var vm = new MatchClockViewModel (project, () => now, () => saves++);
			Assert.That (vm.Clock, Is.EqualTo ("19:58"));
			vm.OneSecondLessCommand.Execute (null);
			Assert.That (vm.Clock, Is.EqualTo ("19:57"));
			vm.OneSecondMoreCommand.Execute (null);
			vm.OneSecondMoreCommand.Execute (null);
			Assert.That (vm.Clock, Is.EqualTo ("19:59"));
			Assert.That (project.Scoreboard.Ticks, Is.EqualTo (new List<int> { 10000, 12000 }));
			Assert.That (saves, Is.EqualTo (3));
			// Antes del saque no hay nada que corregir
			now = 2000;
			vm.Update ();
			Assert.That (vm.OneSecondLessCommand.CanExecute (null), Is.False);
		}
	}
}
