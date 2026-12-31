/*
 * Copyright (C) 2010, Google Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal.Storage.Pack;

using Sharpen;
using ObjectReader = NGit.ObjectReader;
using PackConfig = NGit.Storage.Pack.PackConfig;
using ThreadSafeProgressMonitor = NGit.ThreadSafeProgressMonitor;

internal sealed class DeltaTask : Callable<object> {
	[Sharpen.JavaName("MAX_METER")] internal const long MaxMeter = 9 << 20;

	internal sealed class Block {
		[Sharpen.JavaName("MIN_TOP_PATH")] internal const int MinTopPath = 50 << 20;

		internal readonly List<DeltaTask> tasks;

		internal readonly int threads;

		internal readonly PackConfig config;

		internal readonly ObjectReader templateReader;

		internal readonly DeltaCache dc;

		internal readonly ThreadSafeProgressMonitor pm;

		internal readonly ObjectToPack[] list;

		internal readonly int beginIndex;

		internal readonly int endIndex;

		internal long totalWeight;

		internal long bytesPerUnit;

		internal Block(int threads, PackConfig config, ObjectReader reader, DeltaCache dc, ThreadSafeProgressMonitor pm, ObjectToPack[] list, int begin, int end) {
			this.tasks = new ArrayList<DeltaTask>(threads);
			this.threads = threads;
			this.config = config;
			this.templateReader = reader;
			this.dc = dc;
			this.pm = pm;
			this.list = list;
			this.beginIndex = begin;
			this.endIndex = end;
		}

		internal int Cost() {
			int d = (int)(totalWeight / bytesPerUnit);
			if (totalWeight % bytesPerUnit != 0) {
				d++;
			}
			return d;
		}

		internal DeltaWindow StealWork(DeltaTask forThread) {
			lock (this) {
				for (; ; ) {
					DeltaTask maxTask = null;
					DeltaTask.Slice maxSlice = null;
					int maxWork = 0;
					foreach (DeltaTask task in tasks) {
						DeltaTask.Slice s = task.Remaining();
						if (s != null && maxWork < s.Size()) {
							maxTask = task;
							maxSlice = s;
							maxWork = s.Size();
						}
					}
					if (maxTask == null) {
						return null;
					}
					if (maxTask.TryStealWork(maxSlice)) {
						return forThread.InitWindow(maxSlice);
					}
				}
			}
		}

		internal void PartitionTasks() {
			ArrayList<DeltaTask.WeightedPath> topPaths = ComputeTopPaths();
			Iterator<DeltaTask.WeightedPath> topPathItr = topPaths.Iterator();
			int nextTop = 0;
			long weightPerThread = JavaMath.Max(totalWeight / threads, 1);
			for (int i = beginIndex; i < endIndex; ) {
				DeltaTask task = new DeltaTask(this);
				long w = 0;
				// Assign the thread one top path.
				if (topPathItr.HasNext()) {
					DeltaTask.WeightedPath p = topPathItr.Next();
					w += p.weight;
					task.Add(p.slice);
				}
				// Assign the task thread ~average weight.
				int s = i;
				for (; w < weightPerThread && i < endIndex; ) {
					if (nextTop < topPaths.Size() && i == topPaths.Get(nextTop).slice.beginIndex) {
						if (s < i) {
							task.Add(new DeltaTask.Slice(s, i));
						}
						s = i = topPaths.Get(nextTop++).slice.endIndex;
					}
					else {
						w += DeltaTask.GetAdjustedWeight(list[i++]);
					}
				}
				// Round up the slice to the end of a path.
				if (s < i) {
					int h = list[i - 1].PathHash;
					while (i < endIndex) {
						if (h == list[i].PathHash) {
							i++;
						}
						else {
							break;
						}
					}
					task.Add(new DeltaTask.Slice(s, i));
				}
				if (!task.slices.IsEmpty()) {
					tasks.Add(task);
				}
			}
			while (topPathItr.HasNext()) {
				DeltaTask.WeightedPath p = topPathItr.Next();
				DeltaTask task = new DeltaTask(this);
				task.Add(p.slice);
				tasks.Add(task);
			}
			topPaths = null;
		}

		internal ArrayList<DeltaTask.WeightedPath> ComputeTopPaths() {
			ArrayList<DeltaTask.WeightedPath> topPaths = new ArrayList<DeltaTask.WeightedPath>(threads);
			int cp = beginIndex;
			int ch = list[cp].PathHash;
			long cw = DeltaTask.GetAdjustedWeight(list[cp]);
			totalWeight = cw;
			for (int i = cp + 1; i < endIndex; i++) {
				ObjectToPack o = list[i];
				if (ch != o.PathHash) {
					if (MinTopPath < cw) {
						if (topPaths.Size() < threads) {
							DeltaTask.Slice s = new DeltaTask.Slice(cp, i);
							topPaths.Add(new DeltaTask.WeightedPath(cw, s));
							if (topPaths.Size() == threads) {
								Collections.Sort<DeltaTask.WeightedPath>(topPaths);
							}
						}
						else if (topPaths.Get(0).weight < cw) {
							DeltaTask.Slice s = new DeltaTask.Slice(cp, i);
							DeltaTask.WeightedPath p = new DeltaTask.WeightedPath(cw, s);
							topPaths.Set(0, p);
							if (p.CompareTo(topPaths.Get(1)) > 0) {
								Collections.Sort<DeltaTask.WeightedPath>(topPaths);
							}
						}
					}
					cp = i;
					ch = o.PathHash;
					cw = 0;
				}
				int weight = DeltaTask.GetAdjustedWeight(o);
				cw += weight;
				totalWeight += weight;
			}
			// Sort by starting index to identify gaps later.
			Collections.Sort<DeltaTask.WeightedPath>(topPaths, new ComparatorLambda<DeltaTask.WeightedPath>((a, b) => a.slice.beginIndex - b.slice.beginIndex));
			bytesPerUnit = 1;
			while (MaxMeter <= (totalWeight / bytesPerUnit)) {
				bytesPerUnit <<= 10;
			}
			return topPaths;
		}
	}

	internal static int GetAdjustedWeight(ObjectToPack o) {
		// Edge objects and those with reused deltas do not need to be
		// compressed. For compression calculations, ignore their weights.
		if (o.IsEdge || o.DoNotAttemptDelta()) {
			return 0;
		}
		return o.Weight;
	}

	internal sealed class WeightedPath : Comparable<DeltaTask.WeightedPath> {
		internal readonly long weight;

		internal readonly DeltaTask.Slice slice;

		internal WeightedPath(long weight, DeltaTask.Slice s) {
			this.weight = weight;
			this.slice = s;
		}

		public int CompareTo(DeltaTask.WeightedPath o) {
			int cmp = Long.Signum(weight - o.weight);
			if (cmp != 0) {
				return cmp;
			}
			return slice.beginIndex - o.slice.beginIndex;
		}
	}

	internal sealed class Slice {
		internal readonly int beginIndex;

		internal readonly int endIndex;

		internal Slice(int b, int e) {
			beginIndex = b;
			endIndex = e;
		}

		internal int Size() {
			return endIndex - beginIndex;
		}
	}

	private readonly DeltaTask.Block block;

	internal readonly ArrayDeque<DeltaTask.Slice> slices;

	private ObjectReader or;

	private DeltaWindow dw;

	internal DeltaTask(DeltaTask.Block b) {
		this.block = b;
		this.slices = new ArrayDeque<DeltaTask.Slice>();
	}

	internal void Add(DeltaTask.Slice s) {
		if (!slices.IsEmpty()) {
			DeltaTask.Slice last = slices.GetLast();
			if (last.endIndex == s.beginIndex) {
				slices.RemoveLast();
				slices.Add(new DeltaTask.Slice(last.beginIndex, s.endIndex));
				return;
			}
		}
		slices.Add(s);
	}

	public object Call() {
		or = block.templateReader.NewReader();
		try {
			DeltaWindow w;
			for (; ; ) {
				lock (this) {
					if (slices.IsEmpty()) {
						break;
					}
					w = InitWindow(slices.RemoveFirst());
				}
				RunWindow(w);
			}
			while ((w = block.StealWork(this)) != null) {
				RunWindow(w);
			}
		}
		finally {
			block.pm.EndWorker();
			or.Close();
			or = null;
		}
		return null;
	}

	internal DeltaWindow InitWindow(DeltaTask.Slice s) {
		DeltaWindow w = new DeltaWindow(block.config, block.dc, or, block.pm, block.bytesPerUnit, block.list, s.beginIndex, s.endIndex);
		lock (this) {
			dw = w;
		}
		return w;
	}

	private void RunWindow(DeltaWindow w) {
		try {
			w.Search();
		}
		finally {
			lock (this) {
				dw = null;
			}
		}
	}

	internal DeltaTask.Slice Remaining() {
		lock (this) {
			if (!slices.IsEmpty()) {
				return slices.GetLast();
			}
			DeltaWindow d = dw;
			return d != null ? d.Remaining() : null;
		}
	}

	internal bool TryStealWork(DeltaTask.Slice s) {
		lock (this) {
			if (!slices.IsEmpty() && slices.GetLast().beginIndex == s.beginIndex) {
				slices.RemoveLast();
				return true;
			}
			DeltaWindow d = dw;
			return d != null ? d.TryStealWork(s) : false;
		}
	}
}
