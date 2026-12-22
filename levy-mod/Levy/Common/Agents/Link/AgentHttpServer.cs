using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Terraria.ModLoader;

namespace Levy.Common.Agents.Link
{
	/// <summary>
	/// The agent link: HTTP + JSON on 127.0.0.1 only (never another interface), port <see cref="AgentMode.Port"/>.
	///   POST /tool/&lt;name&gt;   body = JSON args, header "Authorization: Bearer &lt;agent token&gt;"  → {"ok": true, "result": ...} or {"ok": false, "error": "..."}
	///   GET  /tools              the tool list with descriptions and argument schemas (for the MCP wrapper; needs an agent token)
	///   POST /admin/&lt;name&gt;  the run operator's controls (pause, resume, step, add_agent, spawn_agent, map_snapshot, perf...), admin token
	///   GET  /health             no token: {"ok": true, "agents": n, "paused": bool}
	///   GET  /mission?token=T    mission control, the operator's page (AgentMission); GET /admin/mission_map the map PNG it shows
	/// A token names exactly one agent and its body; nothing an agent can call reaches another agent's body, the world outside the body's senses, files or commands.
	/// </summary>
	public static class AgentHttpServer
	{
		private static HttpListener _http;
		private static CancellationTokenSource _cts;
		public static long Requests, Errors;
		public static string Url;

		public static void Start()
		{
			if (_http != null) return;
			_cts = new CancellationTokenSource();
			_http = new HttpListener();
			Url = $"http://127.0.0.1:{AgentMode.Port}/";
			_http.Prefixes.Add(Url);
			_http.Start();
			var ct = _cts.Token; var l = _http;
			Task.Run(async () =>
			{
				while (!ct.IsCancellationRequested)
				{
					HttpListenerContext ctx;
					try { ctx = await l.GetContextAsync(); }
					catch (Exception) { if (ct.IsCancellationRequested) break; continue; }
					_ = Task.Run(() => Handle(ctx));
				}
			});
			ModContent.GetInstance<global::Levy.Levy>().Logger.Info($"[AgentLink] listening on {Url} (admin token in {AgentRunRecorder.TokenFile}); mission control: {Url}mission?token=<admin token> (\"mission_url\" in that file)");
		}

		/// <summary>Kept listening for the life of the process (closing a listener with a pending accept throws on a pool thread); without a world loaded every call answers "no world".</summary>
		public static void Stop() { }

		private static async Task Handle(HttpListenerContext ctx)
		{
			Interlocked.Increment(ref Requests);
			JObject reply = null;
			int code = 200; byte[] raw = null; string rawType = null;
			try
			{
				var req = ctx.Request;
				if (!IPAddress.IsLoopback(req.RemoteEndPoint.Address)) { code = 403; reply = Err("loopback only"); }
				else
				{
					string path = req.Url.AbsolutePath.Trim('/');
					string token = (req.Headers["Authorization"] ?? "").Replace("Bearer", "").Trim();
					JObject args = new JObject();
					if (req.HasEntityBody)
					{
						using var sr = new StreamReader(req.InputStream, Encoding.UTF8);
						string body = await sr.ReadToEndAsync();
						if (!string.IsNullOrWhiteSpace(body)) args = JObject.Parse(body);
					}
					// mission control: the page (a browser cannot send a header on navigation, so the page alone also takes ?token=) and the map PNG; both need the admin token
					bool adminOk = AgentMode.AdminToken != null && (token == AgentMode.AdminToken || (path == "mission" && req.QueryString["token"] == AgentMode.AdminToken));
					if (path == "mission" || path == "admin/mission_map")
					{
						if (!adminOk) { code = 401; reply = Err("admin token required: open /mission?token=<the admin token in tokens.json>"); }
						else if (path == "mission") { raw = AgentMission.Page(); rawType = "text/html; charset=utf-8"; }
						else if (!AgentMode.On || !AgentWorldDriver.WorldUp) { code = 503; reply = Err("no world loaded"); }
						else
						{
							var q = req.QueryString; int I(string k, int d) => int.TryParse(q[k], out int v) ? v : d; bool ex = q["explored"] == "1";
							Func<object> f = q["x"] != null ? () => AgentMission.Crop(I("x", 0), I("y", 0), I("w", 160), I("h", 90), ex) : () => AgentMission.WorldMap(I("scale", 0), ex);
							var task = MainThread.Post(f);
							if (await Task.WhenAny(task, Task.Delay(30000)) != task) { code = 503; reply = Err("the game did not answer in 30 s"); }
							else { raw = (byte[])await task; rawType = "image/png"; }
						}
					}
					else if (path.StartsWith("admin/")) foreach (string qk in req.QueryString.AllKeys) if (qk != null && args[qk] == null) args[qk] = req.QueryString[qk];   // GET /admin/speech?since=N: query values act as arguments
					if (raw != null || reply != null) { }
					else if (!AgentMode.On || !AgentWorldDriver.WorldUp) { code = 503; reply = Err("no world loaded"); }
					else if (path == "health") reply = new JObject { ["ok"] = true, ["agents"] = AgentRegistry.Snapshot().Count, ["paused"] = AgentWorldDriver.WorldHeld, ["player_paused"] = AgentSp.PlayerPaused, ["single_player"] = AgentSp.Active, ["attended"] = AgentWorldDriver.Attended, ["pause_on"] = new JArray(AgentMode.PauseOn), ["pause_timeout_s"] = AgentMode.PauseTimeoutSec, ["humans"] = AgentWorldDriver.HumanNames().Count, ["time_note"] = AgentMode.TimeNote(), ["ticks"] = (long)Terraria.Main.GameUpdateCount };
					else if (path == "ping")
					{
						var pa = AgentRegistry.ByToken(token);
						if (pa == null) { code = 401; reply = Err("unknown agent token"); } else reply = new JObject { ["ok"] = true, ["stopped"] = pa.Stopped, ["agent"] = pa.Id };
					}
					else if (path.StartsWith("admin/"))
					{
						if (token.Length == 0 || token != AgentMode.AdminToken) { code = 401; reply = Err("admin token required"); }
						else reply = await AgentAdmin.Call(path.Substring(6), args);
					}
					else if (path == "tools" || path.StartsWith("tool/"))
					{
						var a = AgentRegistry.ByToken(token);
						if (a == null) { code = 401; reply = Err("unknown agent token"); }
						else if (a.Stopped) { code = 403; reply = Err("this agent was stopped by the operator; no further calls are accepted"); reply["stopped"] = true; }
						else
						{
							AgentWorldDriver.AgentCallBegin();
							try { reply = path == "tools" ? new JObject { ["ok"] = true, ["result"] = AgentTools.Describe(a) } : await AgentTools.Call(a, path.Substring(5), args); }
							finally { AgentWorldDriver.AgentCallEnd(); }
						}
					}
					else { code = 404; reply = Err("no such endpoint: /" + path); }
				}
			}
			catch (JsonException e) { code = 400; reply = Err("bad JSON: " + e.Message); }
			catch (Exception e) { code = 500; reply = Err(Plain(e)); Interlocked.Increment(ref Errors); }
			try
			{
				byte[] b = raw ?? Encoding.UTF8.GetBytes(reply.ToString(Formatting.None));
				ctx.Response.StatusCode = code; ctx.Response.ContentType = rawType ?? "application/json; charset=utf-8"; ctx.Response.ContentLength64 = b.Length;
				if (raw != null) ctx.Response.Headers["Cache-Control"] = "no-store";
				await ctx.Response.OutputStream.WriteAsync(b);
				ctx.Response.Close();
			}
			catch (Exception) { }
		}

		/// <summary>An exception as the agent reads it: a refused argument says what was wrong in plain words; anything else says the game failed and to try again (no class names).</summary>
		public static string Plain(Exception e)
		{
			var m = e.Message ?? "";
			if (e is ArgumentException || e is InvalidOperationException || e is FormatException || e is KeyNotFoundException) return m.Replace("\r", " ").Replace("\n", " ");
			AgentFault.Log("an agent call", e);
			string at = AgentFault.Where(e);
			return "the game could not do that (" + e.GetType().Name + ": " + m.Replace("\r", " ").Replace("\n", " ") + (at.Length > 0 ? ", in " + at : "") + "; the trace is in server.log); try again or ask for something simpler";
		}
		public static JObject Err(string e) => new JObject { ["ok"] = false, ["error"] = e };
	}
}
