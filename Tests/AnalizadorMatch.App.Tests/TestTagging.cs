//
//  Copyright (C) 2026 AnalizadorMatch contributors
//
//  This program is free software; you can redistribute it and/or modify
//  it under the terms of the GNU General Public License as published by
//  the Free Software Foundation; either version 3 of the License, or
//  (at your option) any later version.
//
using System.Linq;
using AnalizadorMatch.App.ViewModels;
using AnalizadorMatch.Core.Common;
using AnalizadorMatch.Core.Store;
using AnalizadorMatch.Core.Store.Templates;
using NUnit.Framework;

namespace Tests.App
{
	public class TestTagging
	{
		[Test]
		public void TagCreatesEventAroundCurrentTimeAndSaves ()
		{
			var project = new Project { Description = new ProjectDescription (), Dashboard = Dashboard.DefaultTemplate (4) };
			int saves = 0;
			int now = 30000;
			var vm = new TaggingViewModel (project, () => new Time (now), p => saves++);
			Assert.That (vm.Buttons.Count, Is.EqualTo (8), "4 categories + score and card buttons");
			var b = vm.Buttons [0];
			b.Button.Start = new Time (10000);
			b.Button.Stop = new Time (5000);

			b.Tag.Execute (b);
			var evt = project.Timeline.Single ();
			Assert.That (evt.EventType, Is.SameAs (b.Button.EventType));
			Assert.That (evt.Start.MSeconds, Is.EqualTo (20000));
			Assert.That (evt.Stop.MSeconds, Is.EqualTo (35000));
			Assert.That (evt.EventTime.MSeconds, Is.EqualTo (30000));
			Assert.That (saves, Is.EqualTo (1));
			Assert.That (b.CountText, Is.EqualTo ("1 evento"));

			now = 3000; // cerca del inicio: no empieza antes de 0
			b.Tag.Execute (b);
			Assert.That (project.Timeline.Last ().Start.MSeconds, Is.EqualTo (0));
			Assert.That (b.CountText, Is.EqualTo ("2 eventos"));
		}

		[Test]
		public void HotKeyTagsTheRightButton ()
		{
			var project = new Project { Description = new ProjectDescription (), Dashboard = Dashboard.DefaultTemplate (2) };
			var vm = new TaggingViewModel (project, () => new Time (1000), p => { });
			vm.Buttons [1].Button.HotKey = Keyboard.ParseName ("g");
			Assert.That (vm.TryTagByKey (Keyboard.ParseName ("x")), Is.False);
			Assert.That (vm.TryTagByKey (new HotKey { Key = 'g', Modifier = -1 }), Is.True);
			Assert.That (vm.Buttons [1].Count, Is.EqualTo (1));
			Assert.That (vm.Buttons [0].Count, Is.EqualTo (0));
		}
	}
}
