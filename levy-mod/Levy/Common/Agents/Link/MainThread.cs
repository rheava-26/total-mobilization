using System;
using System.Collections.Concurrent;
using System.Threading.Tasks;

namespace Levy.Common.Agents.Link
{
	/// <summary>
	/// Work the HTTP threads hand to the game thread. Terraria's world state is only touched on the server's main loop; a tool call queues a closure here and waits for its result.
	/// The queue is drained once per server-loop pass (<see cref="AgentWorldDriver"/>), also while the world is paused, so a frozen world still answers status and look.
	/// </summary>
	public static class MainThread
	{
		private sealed class Job { public Func<object> Work; public TaskCompletionSource<object> Done; }
		private static readonly ConcurrentQueue<Job> Q = new();
		/// <summary>Jobs run in the last drain pass, and total since start (diagnostics).</summary>
		public static long Ran;

		public static Task<object> Post(Func<object> work)
		{
			var j = new Job { Work = work, Done = new TaskCompletionSource<object>(TaskCreationOptions.RunContinuationsAsynchronously) };
			Q.Enqueue(j);
			return j.Done.Task;
		}

		/// <summary>Runs queued jobs on the calling (main) thread, at most <paramref name="max"/> of them.</summary>
		public static void Drain(int max = 64)
		{
			for (int i = 0; i < max && Q.TryDequeue(out var j); i++)
			{
				try { j.Done.TrySetResult(j.Work()); }
				catch (Exception e) { j.Done.TrySetException(e); }
				Ran++;
			}
		}

		public static void Clear() { while (Q.TryDequeue(out var j)) j.Done.TrySetCanceled(); }
	}
}
