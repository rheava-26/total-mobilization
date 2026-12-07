using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Terraria.ModLoader;

namespace Levy.Common.Agents.Link
{
	/// <summary>
	/// Failures of the game under an agent's call (anything that is not a plain refusal). The agent is told what failed (the exception's type, message and the innermost frame in plain words) and the whole
	/// exception with its stack goes to server.log once per distinct fault, so a call that fails the same way on every try leaves one readable trace and not a flood.
	/// </summary>
	public static class AgentFault
	{
		public static long Total, Distinct;
		private static readonly HashSet<string> _seen = new();

		/// <summary>The innermost frame that has a method, as "Type.Method" ("Recipe.FindRecipes"), or "" when none.</summary>
		public static string Where(Exception e)
		{
			try
			{
				var st = new StackTrace(e, false);
				for (int i = 0; i < st.FrameCount; i++)
				{
					var m = st.GetFrame(i)?.GetMethod(); if (m == null || m.DeclaringType == null) continue;
					Type dt = m.DeclaringType; string nm = m.Name;
					if (dt.Name.StartsWith("<") && dt.DeclaringType != null) { dt = dt.DeclaringType; nm = nm.StartsWith("<") ? "a lambda" : nm; } // a compiler-made closure: the type it sits in
					return dt.Name + "." + nm;
				}
			}
			catch (Exception) { }
			return "";
		}

		/// <summary>Logs the exception with its stack the first time this kind of fault is seen (type + innermost two frames); later ones only count.</summary>
		public static void Log(string what, Exception e)
		{
			Total++;
			string key;
			try { key = e.GetType().Name + "|" + string.Join("|", new StackTrace(e, false).GetFrames().Take(2).Select(f => f.GetMethod()?.DeclaringType?.Name + "." + f.GetMethod()?.Name)); }
			catch (Exception) { key = e.GetType().Name; }
			lock (_seen) { if (_seen.Count > 200 || !_seen.Add(key)) return; Distinct++; }
			try { ModContent.GetInstance<global::Levy.Levy>().Logger.Warn($"[AgentLink] {what} threw {e.GetType().Name} (first of its kind; {Total} fault(s) so far): {e}"); } catch (Exception) { }
		}
	}
}
