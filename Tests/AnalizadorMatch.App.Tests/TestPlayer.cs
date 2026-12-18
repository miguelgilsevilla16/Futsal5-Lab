//
//  Copyright (C) 2026 AnalizadorMatch contributors
//
//  This program is free software; you can redistribute it and/or modify
//  it under the terms of the GNU General Public License as published by
//  the Free Software Foundation; either version 3 of the License, or
//  (at your option) any later version.
//
using System;
using AnalizadorMatch.App.ViewModels;
using Avalonia.Headless.NUnit;
using AnalizadorMatch.Core.Common;
using AnalizadorMatch.Core.Handlers;
using AnalizadorMatch.Core.Interfaces.Multimedia;
using AnalizadorMatch.Core.Store;
using NUnit.Framework;

namespace Tests.App
{
	class FakePlayer : IPlayer
	{
		public string Log = "";
		public bool OpenResult = true;
		public int Pos;
#pragma warning disable CS0067 // IPlayer exige estos eventos; el fake no emite errores, fin de fichero ni cambios de estado
		public event ErrorHandler Error;
		public event EosHandler Eos;
		public event StateChangeHandler StateChange;
		public event ReadyToSeekHandler ReadyToSeek;
#pragma warning restore CS0067
		public Time StreamLength => new Time (60000);
		public Time CurrentTime => new Time (Pos);
		public double Volume { get; set; } = 1;
		public bool Playing { get; set; }
		public double Rate { get; set; } = 1;
		public IntPtr WindowHandle { set { Log += "win;"; } }
		public void Play () { Playing = true; Log += "play;"; }
		public void Pause () { Playing = false; Log += "pause;"; }
		public void Stop () { }
		public bool Seek (Time t, bool accurate = false, bool sync = false) { Pos = t.MSeconds; Log += "seek" + t.MSeconds + ";"; return true; }
		public bool SeekToNextFrame () { Pos += 40; return true; }
		public bool SeekToPreviousFrame () { Pos -= 40; return true; }
		public void Expose () { }
		public void Close () { }
		public bool Open (string mrl) => OpenResult;
		public bool Open (MediaFile mf) => OpenResult;
		public Image GetCurrentFrame (int w = -1, int h = -1) => null;
		public void Dispose () { Log += "dispose;"; }
	}

	public class TestPlayerViewModel
	{
		static MediaFile File => new MediaFile { FilePath = "x.mp4", Duration = new Time (60000), Fps = 25 };

		[AvaloniaTest]
		public void ControlsDriveThePlayer ()
		{
			var fake = new FakePlayer ();
			var vm = new PlayerViewModel (() => fake);
			Assert.That (vm.PlayPauseCommand.CanExecute (null), Is.False, "nothing loaded");
			vm.WindowHandle = (IntPtr)1;
			vm.Open (File);
			Assert.That (vm.Loaded, Is.True);
			Assert.That (fake.Log, Does.StartWith ("win;"), "window handle passed before opening");
			Assert.That (vm.DurationText, Is.EqualTo ("00:01:00:00"));

			vm.PlayPauseCommand.Execute (null);
			vm.PlayPauseCommand.Execute (null);
			Assert.That (fake.Log, Does.Contain ("play;pause;"));

			Assert.That (fake.Volume, Is.EqualTo (1));
			vm.ToggleMuteCommand.Execute (null);
			Assert.That (fake.Volume, Is.EqualTo (0), "silenciado");
			vm.ToggleMuteCommand.Execute (null);
			Assert.That (fake.Volume, Is.EqualTo (1), "sonido activado");

			vm.Position = 23560;   // arrastrar la barra
			Assert.That (fake.Pos, Is.EqualTo (23560));
			Assert.That (vm.Timecode, Is.EqualTo ("00:00:23:14"), "frames at 25 fps");
			vm.NextFrameCommand.Execute (null);
			Assert.That (vm.Position, Is.EqualTo (23600));
			Assert.That (fake.Log, Does.Not.Contain ("seek23600"), "refreshing position must not seek");

			vm.SkipForwardCommand.Execute (null);
			Assert.That (fake.Pos, Is.EqualTo (28600), "+5 s");
			vm.SkipBackCommand.Execute (null);
			vm.SkipBackCommand.Execute (null);
			vm.SkipBackCommand.Execute (null);
			vm.SkipBackCommand.Execute (null);
			vm.SkipBackCommand.Execute (null);
			vm.SkipBackCommand.Execute (null);
			Assert.That (fake.Pos, Is.EqualTo (0), "no baja de 0");

			vm.Rate = 0.5;
			Assert.That (fake.Rate, Is.EqualTo (0.5));
			vm.Close ();
			Assert.That (fake.Log, Does.EndWith ("dispose;"));
		}

		[AvaloniaTest]
		public void OpenFailureIsReported ()
		{
			var vm = new PlayerViewModel (() => new FakePlayer { OpenResult = false });
			vm.Open (File);
			Assert.That (vm.Loaded, Is.False);
			Assert.That (vm.Error, Does.Contain ("x.mp4"));
		}
	}
}

namespace Tests.App
{
	using System.IO;
	using AnalizadorMatch.App;
	using AnalizadorMatch.App.Views;

	public class TestStartup
	{
		/// <summary>La ventana completa, como en App.axaml.cs (con reproductor), debe abrirse.</summary>
		[AvaloniaTest]
		public void MainWindowOpensWithAllServices ()
		{
			string dir = Path.Combine (Path.GetTempPath (), "am-start-" + Guid.NewGuid ().ToString ("N"));
			try {
				var vm = new MainWindowViewModel (new ProjectsViewModel (new AppServices (dir), p => null),
					new PlayerViewModel (() => new FakePlayer ()));
				var w = new MainWindow { DataContext = vm };
				w.Show ();
				vm.ShowSectionCommand.Execute (Section.Analysis);
				Avalonia.Threading.Dispatcher.UIThread.RunJobs ();
				Assert.That (w.IsVisible, Is.True);
			} finally {
				Directory.Delete (dir, true);
			}
		}
	}
}
