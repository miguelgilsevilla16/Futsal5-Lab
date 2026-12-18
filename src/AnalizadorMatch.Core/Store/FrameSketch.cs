//
//  Copyright (C) 2026 AnalizadorMatch contributors
//
//  This program is free software; you can redistribute it and/or modify
//  it under the terms of the GNU General Public License as published by
//  the Free Software Foundation; either version 3 of the License, or
//  (at your option) any later version.
//
using System.Collections.Generic;

namespace AnalizadorMatch.Core.Store
{
	/// <summary>Forma dibujada sobre un fotograma. Coordenadas 0–1 del fotograma (independientes de la resolución).</summary>
	public class SketchShape
	{
		/// <summary>line, arrow, circle o text.</summary>
		public string Kind { get; set; } = "arrow";
		public double X1 { get; set; }
		public double Y1 { get; set; }
		public double X2 { get; set; }
		public double Y2 { get; set; }
		public string Text { get; set; }
		public string Color { get; set; } = "#E8A33D";

		public SketchShape Clone () => (SketchShape)MemberwiseClone ();
	}

	/// <summary>Dibujo sobre un fotograma, guardado en el instante del vídeo indicado.</summary>
	public class FrameSketch
	{
		public int TimeMs { get; set; }
		public List<SketchShape> Shapes { get; set; } = new List<SketchShape> ();
	}
}
