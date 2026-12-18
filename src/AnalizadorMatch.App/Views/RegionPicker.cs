//
//  Copyright (C) 2026 AnalizadorMatch contributors
//
//  This program is free software; you can redistribute it and/or modify
//  it under the terms of the GNU General Public License as published by
//  the Free Software Foundation; either version 3 of the License, or
//  (at your option) any later version.
//
using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Imaging;

namespace AnalizadorMatch.App.Views
{
	/// <summary>Muestra un fotograma y un rectángulo (fracciones 0–1 de la imagen) que se puede dibujar con el ratón.</summary>
	public class RegionPicker : Control
	{
		public static readonly StyledProperty<Bitmap> SourceProperty = AvaloniaProperty.Register<RegionPicker, Bitmap> (nameof (Source));
		public static readonly StyledProperty<Rect> RegionProperty = AvaloniaProperty.Register<RegionPicker, Rect> (nameof (Region), defaultBindingMode: Avalonia.Data.BindingMode.TwoWay);
		public static readonly StyledProperty<bool> CanDrawProperty = AvaloniaProperty.Register<RegionPicker, bool> (nameof (CanDraw));

		Point? anchor;

		static RegionPicker ()
		{
			AffectsRender<RegionPicker> (SourceProperty, RegionProperty);
			AffectsMeasure<RegionPicker> (SourceProperty);
		}

		public Bitmap Source { get => GetValue (SourceProperty); set => SetValue (SourceProperty, value); }
		public Rect Region { get => GetValue (RegionProperty); set => SetValue (RegionProperty, value); }
		public bool CanDraw { get => GetValue (CanDrawProperty); set => SetValue (CanDrawProperty, value); }

		/// <summary>Zona del control que ocupa la imagen (ajustada sin deformar).</summary>
		public Rect ImageRect {
			get {
				var s = Source;
				if (s == null || Bounds.Width <= 0 || Bounds.Height <= 0)
					return default;
				double k = Math.Min (Bounds.Width / s.Size.Width, Bounds.Height / s.Size.Height);
				double w = s.Size.Width * k, h = s.Size.Height * k;
				return new Rect ((Bounds.Width - w) / 2, (Bounds.Height - h) / 2, w, h);
			}
		}

		public override void Render (DrawingContext ctx)
		{
			var r = ImageRect;
			if (Source == null || r.Width <= 0)
				return;
			ctx.DrawImage (Source, new Rect (Source.Size), r);
			var g = Region;
			if (g.Width <= 0 || g.Height <= 0)
				return;
			var box = new Rect (r.X + g.X * r.Width, r.Y + g.Y * r.Height, g.Width * r.Width, g.Height * r.Height);
			ctx.DrawRectangle (new SolidColorBrush (Color.FromArgb (40, 232, 163, 61)), new Pen (new SolidColorBrush (Color.Parse ("#E8A33D")), 2), box.Inflate (2));
		}

		Point ToFraction (Point p)
		{
			var r = ImageRect;
			return new Point (Math.Clamp ((p.X - r.X) / r.Width, 0, 1), Math.Clamp ((p.Y - r.Y) / r.Height, 0, 1));
		}

		protected override void OnPointerPressed (PointerPressedEventArgs e)
		{
			if (!CanDraw || ImageRect.Width <= 0)
				return;
			anchor = ToFraction (e.GetPosition (this));
			Region = default;
			e.Pointer.Capture (this);
		}

		protected override void OnPointerMoved (PointerEventArgs e)
		{
			if (anchor == null)
				return;
			var p = ToFraction (e.GetPosition (this));
			var a = anchor.Value;
			Region = new Rect (Math.Min (a.X, p.X), Math.Min (a.Y, p.Y), Math.Abs (a.X - p.X), Math.Abs (a.Y - p.Y));
		}

		protected override void OnPointerReleased (PointerReleasedEventArgs e)
		{
			anchor = null;
			e.Pointer.Capture (null);
		}
	}
}
