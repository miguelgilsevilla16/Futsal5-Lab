//
//  Copyright (C) 2026 AnalizadorMatch contributors
//
//  This program is free software; you can redistribute it and/or modify
//  it under the terms of the GNU General Public License as published by
//  the Free Software Foundation; either version 3 of the License, or
//  (at your option) any later version.
//
using Avalonia.Headless.NUnit;
using NUnit.Framework;
using SkiaSharp;
using AnalizadorMatch.App.ViewModels;
using AnalizadorMatch.Core.Store;

namespace Tests.App
{
	public class TestClockThumb
	{
		[Test]
		public void CropPngIsTheZoneScaledUp ()
		{
			// Zona 50x20 px a partir de (10,10) en un fotograma 100x50: escala 6 → 300x120
			using var frame = new SKBitmap (100, 50);
			byte[] png = ScoreboardSetupViewModel.CropPng (frame, 0.1, 0.2, 0.5, 0.4);
			Assert.That (png, Is.Not.Null);
			using var decoded = SKBitmap.Decode (png);
			Assert.That (decoded.Width, Is.EqualTo (300));
			Assert.That (decoded.Height, Is.EqualTo (120));
		}

		[Test]
		public void CropPngIsNullWithoutFrameOrZone ()
		{
			using var frame = new SKBitmap (100, 50);
			Assert.That (ScoreboardSetupViewModel.CropPng (null, 0.1, 0.2, 0.5, 0.4), Is.Null);
			Assert.That (ScoreboardSetupViewModel.CropPng (frame, 0.1, 0.2, 0, 0.4), Is.Null);
		}

		[AvaloniaTest]
		public void SavedThumbnailIsShownAndReplacedWhenItChanges ()
		{
			using var frame = new SKBitmap (100, 50);
			var project = new AnalizadorMatch.Core.Store.Project ();
			var vm = new MatchClockViewModel (project, () => 0, () => { });
			Assert.That (vm.ClockThumb, Is.Null, "sin marcador guardado no hay miniatura");

			project.Scoreboard = new ScoreboardInfo { CropPng = ScoreboardSetupViewModel.CropPng (frame, 0.1, 0.2, 0.5, 0.4) };
			vm.Update ();
			Assert.That (vm.ClockThumb, Is.Not.Null);
			var first = vm.ClockThumb;

			vm.Update ();
			Assert.That (vm.ClockThumb, Is.SameAs (first), "no decodificar de nuevo si el PNG no cambió");
		}
	}
}
