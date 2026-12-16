// 
//  Copyright (C) 2011 Andoni Morales Alastruey
// 
//  This program is free software; you can redistribute it and/or modify
//  it under the terms of the GNU General Public License as published by
//  the Free Software Foundation; either version 2 of the License, or
//  (at your option) any later version.
// 
//  This program is distributed in the hope that it will be useful,
//  but WITHOUT ANY WARRANTY; without even the implied warranty of
//  MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE. See the
//  GNU General Public License for more details.
//  
//  You should have received a copy of the GNU General Public License
//  along with this program; if not, write to the Free Software
//  Foundation, Inc., 51 Franklin St, Fifth Floor, Boston, MA 02110-1301, USA.
// 
using System;
using System.Collections.Generic;
using AnalizadorMatch.Core.Store;
using AnalizadorMatch.Core.Store.Templates;

namespace AnalizadorMatch.Core.Interfaces
{
	public interface ITemplate: IStorable
	{
		string Name { get; set; }

		bool Static  { get; set; }
	}

	public interface ITemplateProvider
	{
		List<string> TemplatesNames { get; }

		bool Exists (string name);

		/// <summary>Plantilla del sistema (de solo lectura; Static no se serializa).</summary>
		bool IsSystem (string name);

		void Copy (string orig, string copy);

		void Delete (string templateName);

		void Create (string templateName, params object[] list);
	}

	public interface ITemplateProvider<T>: ITemplateProvider where T: ITemplate
	{
		List<T> Templates { get; }

		T Load (string name);

		T LoadFile (string filename);

		void Save (T template);

		void Update (T template);

		void Register (T template);
	}

	public interface ICategoriesTemplatesProvider: ITemplateProvider<Dashboard>
	{

	}

	public interface ITeamTemplatesProvider: ITemplateProvider<Team>
	{

	}
}

