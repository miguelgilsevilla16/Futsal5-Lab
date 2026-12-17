//
//  Copyright (C) 2026 AnalizadorMatch contributors
//
//  This program is free software; you can redistribute it and/or modify
//  it under the terms of the GNU General Public License as published by
//  the Free Software Foundation; either version 3 of the License, or
//  (at your option) any later version.
//
using System.Collections.Generic;
using System.Linq;

namespace AnalizadorMatch.App.Scoreboard
{
	/// <summary>
	/// Corrección manual de la reanudación de una parada: el usuario indica en qué instante del vídeo el reloj vuelve a contar
	/// y se añaden los cambios de segundo que faltan, a 1 s exacto desde el siguiente cambio detectado hacia atrás.
	/// No inventa ticks por su cuenta: solo actúa cuando el usuario lo pide.
	/// </summary>
	public static class ClockCorrection
	{
		const int MIN_STOP_MS = 4000;   // hueco mínimo entre ticks para considerarlo parada
		const int MARGIN_MS = 300;      // tolerancia al marcar el instante de reanudación
		const int MIN_SPACING_MS = 700; // cambios de segundo nunca más juntos que esto

		/// <summary>Ticks con los cambios que faltan entre resumeMs y el primer tick posterior a la parada. Sin cambio si no hay parada.</summary>
		public static List<int> FixResume (IReadOnlyList<int> ticks, int resumeMs)
		{
			var sorted = ticks.OrderBy (t => t).ToList ();
			int next = sorted.FindIndex (t => t > resumeMs);
			if (next <= 0)
				return sorted;
			int prev = sorted [next - 1], nextMs = sorted [next];
			if (nextMs - prev < MIN_STOP_MS || resumeMs <= prev + MIN_SPACING_MS || resumeMs >= nextMs - MIN_SPACING_MS)
				return sorted;
			var added = new List<int> ();
			for (int k = 1; ; k++) {
				int ms = nextMs - 1000 * k;
				if (ms < resumeMs - MARGIN_MS || ms <= prev + MIN_SPACING_MS)
					break;
				added.Add (ms);
			}
			return sorted.Concat (added).OrderBy (t => t).ToList ();
		}
	}
}
