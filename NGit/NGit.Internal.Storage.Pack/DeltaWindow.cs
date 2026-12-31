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
using IProgressMonitor = NGit.IProgressMonitor;
using LargeObjectException = NGit.Errors.LargeObjectException;
using ObjectReader = NGit.ObjectReader;
using PackConfig = NGit.Storage.Pack.PackConfig;
using TemporaryBuffer = NGit.Util.TemporaryBuffer;

internal sealed class DeltaWindow {
	[Sharpen.JavaName("NEXT_RES")] private const bool NextRes = false;

	[Sharpen.JavaName("NEXT_SRC")] private const bool NextSrc = true;

	private readonly PackConfig config;

	private readonly DeltaCache deltaCache;

	private readonly ObjectReader reader;

	private readonly IProgressMonitor monitor;

	private readonly long bytesPerUnit;

	private long bytesProcessed;

	/// <summary>Maximum number of bytes to admit to the window at once.</summary>
	private readonly long maxMemory;

	/// <summary>Maximum depth we should create for any delta chain.</summary>
	private readonly int maxDepth;

	private readonly ObjectToPack[] toSearch;

	private int cur;

	private int end;

	/// <summary>Amount of memory we have loaded right now.</summary>
	private long loaded;

	// The object we are currently considering needs a lot of state:
	/// <summary>Window entry of the object we are currently considering.</summary>
	private DeltaWindowEntry res;

	/// <summary>If we have chosen a base, the window entry it was created from.</summary>
	private DeltaWindowEntry bestBase;

	private int deltaLen;

	private object deltaBuf;

	/// <summary>Used to compress cached deltas.</summary>
	private global::Sharpen.Deflater deflater;

	internal DeltaWindow(PackConfig pc, DeltaCache dc, ObjectReader or, IProgressMonitor pm, long bpu, ObjectToPack[] @in, int beginIndex, int endIndex) {
		config = pc;
		deltaCache = dc;
		reader = or;
		monitor = pm;
		bytesPerUnit = bpu;
		toSearch = @in;
		cur = beginIndex;
		end = endIndex;
		maxMemory = JavaMath.Max(0, config.DeltaSearchMemoryLimit);
		maxDepth = config.MaxDeltaDepth;
		res = DeltaWindowEntry.CreateWindow(config.DeltaSearchWindowSize);
	}

	internal DeltaTask.Slice Remaining() {
		lock (this) {
			int e = end;
			int halfRemaining = (e - cur) >>> 1;
			if (0 == halfRemaining) {
				return null;
			}
			int split = e - halfRemaining;
			int h = toSearch[split].PathHash;
			// Attempt to split on the next path after the 50% split point.
			for (int n = split + 1; n < e; n++) {
				if (h != toSearch[n].PathHash) {
					return new DeltaTask.Slice(n, e);
				}
			}
			if (h != toSearch[cur].PathHash) {
				// Try to split on the path before the 50% split point.
				// Do not split the path currently being processed.
				for (int p = split - 1; cur < p; p--) {
					if (h != toSearch[p].PathHash) {
						return new DeltaTask.Slice(p + 1, e);
					}
				}
			}
			return null;
		}
	}

	internal bool TryStealWork(DeltaTask.Slice s) {
		lock (this) {
			if (s.beginIndex <= cur || end <= s.beginIndex) {
				return false;
			}
			end = s.beginIndex;
			return true;
		}
	}

	internal void Search() {
		try {
			for (; ; ) {
				ObjectToPack next;
				lock (this) {
					if (end <= cur) {
						break;
					}
					next = toSearch[cur++];
				}
				if (maxMemory != 0) {
					Clear(res);
					long need = EstimateSize(next);
					DeltaWindowEntry n = res.next;
					for (; maxMemory < loaded + need && n != res; n = n.next) {
						Clear(n);
					}
				}
				res.Set(next);
				ClearWindowOnTypeSwitch();
				if (res.@object.IsEdge || res.@object.DoNotAttemptDelta()) {
					// We don't actually want to make a delta for
					// them, just need to push them into the window
					// so they can be read by other objects.
					KeepInWindow();
				}
				else {
					// Search for a delta for the current window slot.
					if (bytesPerUnit <= (bytesProcessed += next.Weight)) {
						int d = (int)(bytesProcessed / bytesPerUnit);
						monitor.Update(d);
						bytesProcessed -= d * bytesPerUnit;
					}
					SearchInWindow();
				}
			}
		}
		finally {
			if (deflater != null) {
				deflater.End();
			}
		}
	}

	private static long EstimateSize(ObjectToPack ent) {
		return DeltaIndex.EstimateIndexSize(ent.Weight);
	}

	private static long EstimateIndexSize(DeltaWindowEntry ent) {
		if (ent.buffer == null) {
			return EstimateSize(ent.@object);
		}
		int len = ent.buffer.Length;
		return DeltaIndex.EstimateIndexSize(len) - len;
	}

	private void ClearWindowOnTypeSwitch() {
		DeltaWindowEntry p = res.prev;
		if (!p.Empty() && res.Type() != p.Type()) {
			for (; p != res; p = p.prev) {
				Clear(p);
			}
		}
	}

	private void Clear(DeltaWindowEntry ent) {
		if (ent.index != null) {
			loaded -= ent.index.IndexSize;
		}
		else if (ent.buffer != null) {
			loaded -= ent.buffer.Length;
		}
		ent.Set(null);
	}

	private void SearchInWindow() {
		// Loop through the window backwards, considering every entry.
		// This lets us look at the bigger objects that came before.
		for (DeltaWindowEntry src = res.prev; src != res; src = src.prev) {
			if (src.Empty()) {
				break;
			}
			if (Delta(src)) {
				continue;
			}
			bestBase = null;
			deltaBuf = null;
			return;
		}
		// We couldn't find a suitable delta for this object, but it may
		// still be able to act as a base for another one.
		if (bestBase == null) {
			KeepInWindow();
			return;
		}
		// Select this best matching delta as the base for the object.
		//
		ObjectToPack srcObj = bestBase.@object;
		ObjectToPack resObj = res.@object;
		if (srcObj.IsEdge) {
			// The source (the delta base) is an edge object outside of the
			// pack. Its part of the common base set that the peer already
			// has on hand, so we don't want to send it. We have to store
			// an ObjectId and *NOT* an ObjectToPack for the base to ensure
			// the base isn't included in the outgoing pack file.
			resObj.SetDeltaBase(srcObj.Copy());
		}
		else {
			// The base is part of the pack we are sending, so it should be
			// a direct pointer to the base.
			resObj.SetDeltaBase(srcObj);
		}
		int depth = srcObj.DeltaDepth + 1;
		resObj.DeltaDepth = depth;
		resObj.ClearReuseAsIs();
		CacheDelta(srcObj, resObj);
		if (depth < maxDepth) {
			// Reorder the window so that the best base will be tested
			// first for the next object, and the current object will
			// be the second candidate to consider before any others.
			res.MakeNext(bestBase);
			res = bestBase.next;
		}
		bestBase = null;
		deltaBuf = null;
	}

	private bool Delta(DeltaWindowEntry src) {
		// If the sizes are radically different, this is a bad pairing.
		if (res.Size() < src.Size() >>> 4) {
			return NextSrc;
		}
		int msz = DeltaSizeLimit(src);
		if (msz <= 8) {
			return NextSrc;
		}
		// If we have to insert a lot to make this work, find another.
		if (res.Size() - src.Size() > msz) {
			return NextSrc;
		}
		DeltaIndex srcIndex;
		try {
			srcIndex = Index(src);
		}
		catch (LargeObjectException tooBig) {
			// If the source is too big to work on, skip it.
			return NextSrc;
		}
		catch (System.IO.IOException notAvailable) {
			if (src.@object.IsEdge) {
				return NextSrc;
			}
			throw notAvailable;
		}
		byte[] resBuf;
		try {
			resBuf = Buffer(res);
		}
		catch (LargeObjectException tooBig) {
			// If its too big, move on to another item.
			return NextRes;
		}
		try {
			OutputStream delta = msz <= (8 << 10) ? new DeltaWindow.ArrayStream(msz) : new TemporaryBuffer.Heap(msz);
			if (srcIndex.Encode(delta, resBuf, msz)) {
				SelectDeltaBase(src, delta);
			}
		}
		catch (System.IO.IOException deltaTooBig) {
			// Unlikely, encoder should see limit and return false.
		}
		return NextSrc;
	}

	private void SelectDeltaBase(DeltaWindowEntry src, OutputStream delta) {
		bestBase = src;
		if (delta is DeltaWindow.ArrayStream) {
			DeltaWindow.ArrayStream a = (DeltaWindow.ArrayStream)delta;
			deltaBuf = a.buf;
			deltaLen = a.cnt;
		}
		else {
			TemporaryBuffer.Heap b = (TemporaryBuffer.Heap)delta;
			deltaBuf = b;
			deltaLen = (int)b.Length();
		}
	}

	private int DeltaSizeLimit(DeltaWindowEntry src) {
		if (bestBase == null) {
			// Any delta should be no more than 50% of the original size
			// (for text files deflate of whole form should shrink 50%).
			int n = res.Size() >>> 1;
			// Evenly distribute delta size limits over allowed depth.
			// If src is non-delta (depth = 0), delta <= 50% of original.
			// If src is almost at limit (9/10), delta <= 10% of original.
			return n * (maxDepth - src.Depth()) / maxDepth;
		}
		// With a delta base chosen any new delta must be "better".
		// Retain the distribution described above.
		int d = bestBase.Depth();
		int n_1 = deltaLen;
		// If src is whole (depth=0) and base is near limit (depth=9/10)
		// any delta using src can be 10x larger and still be better.
		//
		// If src is near limit (depth=9/10) and base is whole (depth=0)
		// a new delta dependent on src must be 1/10th the size.
		return n_1 * (maxDepth - src.Depth()) / (maxDepth - d);
	}

	private void CacheDelta(ObjectToPack srcObj, ObjectToPack resObj) {
		if (deltaCache.CanCache(deltaLen, srcObj, resObj)) {
			try {
				byte[] zbuf = new byte[DeflateBound(deltaLen)];
				DeltaWindow.ZipStream zs = new DeltaWindow.ZipStream(Deflater(), zbuf);
				if (deltaBuf is byte[]) {
					zs.Write((byte[])deltaBuf, 0, deltaLen);
				}
				else {
					((TemporaryBuffer.Heap)deltaBuf).WriteTo(zs, null);
				}
				deltaBuf = null;
				int len = zs.Finish();
				resObj.SetCachedDelta(deltaCache.Cache(zbuf, len, deltaLen));
				resObj.CachedSize = deltaLen;
			}
			catch (System.IO.IOException err) {
				deltaCache.Credit(deltaLen);
			}
			catch (System.OutOfMemoryException err) {
				deltaCache.Credit(deltaLen);
			}
		}
	}

	private static int DeflateBound(int insz) {
		return insz + ((insz + 7) >> 3) + ((insz + 63) >> 6) + 11;
	}

	private void KeepInWindow() {
		res = res.next;
	}

	private DeltaIndex Index(DeltaWindowEntry ent) {
		DeltaIndex idx = ent.index;
		if (idx == null) {
			CheckLoadable(ent, EstimateIndexSize(ent));
			try {
				idx = new DeltaIndex(Buffer(ent));
			}
			catch (System.OutOfMemoryException noMemory) {
				LargeObjectException.OutOfMemory e;
				e = new LargeObjectException.OutOfMemory(noMemory);
				e.SetObjectId(ent.@object);
				throw e;
			}
			if (maxMemory != 0) {
				loaded += idx.IndexSize - idx.SourceSize;
			}
			ent.index = idx;
		}
		return idx;
	}

	private byte[] Buffer(DeltaWindowEntry ent) {
		byte[] buf = ent.buffer;
		if (buf == null) {
			CheckLoadable(ent, ent.Size());
			buf = PackWriter.Buffer(config, reader, ent.@object);
			if (maxMemory != 0) {
				loaded += buf.Length;
			}
			ent.buffer = buf;
		}
		return buf;
	}

	private void CheckLoadable(DeltaWindowEntry ent, long need) {
		if (maxMemory == 0) {
			return;
		}
		DeltaWindowEntry n = res.next;
		for (; maxMemory < loaded + need; n = n.next) {
			Clear(n);
			if (n == ent) {
				throw new LargeObjectException.ExceedsLimit(maxMemory, loaded + need);
			}
		}
	}

	private global::Sharpen.Deflater Deflater() {
		if (deflater == null) {
			deflater = new global::Sharpen.Deflater(config.CompressionLevel);
		}
		else {
			deflater.Reset();
		}
		return deflater;
	}

	internal sealed class ZipStream : OutputStream {
		internal readonly global::Sharpen.Deflater deflater;

		internal readonly byte[] zbuf;

		internal int outPtr;

		internal ZipStream(global::Sharpen.Deflater deflater, byte[] zbuf) {
			this.deflater = deflater;
			this.zbuf = zbuf;
		}

		internal int Finish() {
			deflater.Finish();
			for (; ; ) {
				if (outPtr == zbuf.Length) {
					throw new System.IO.EndOfStreamException();
				}
				int n = deflater.Deflate(zbuf, outPtr, zbuf.Length - outPtr);
				if (n == 0) {
					if (deflater.Finished()) {
						return outPtr;
					}
					throw new System.IO.IOException();
				}
				outPtr += n;
			}
		}

		public override void Write(byte[] b, int off, int len) {
			deflater.SetInput(b, off, len);
			for (; ; ) {
				if (outPtr == zbuf.Length) {
					throw new System.IO.EndOfStreamException();
				}
				int n = deflater.Deflate(zbuf, outPtr, zbuf.Length - outPtr);
				if (n == 0) {
					if (deflater.NeedsInput()) {
						break;
					}
					throw new System.IO.IOException();
				}
				outPtr += n;
			}
		}

		public override void Write(int b) {
			throw new System.NotSupportedException();
		}
	}

	internal sealed class ArrayStream : OutputStream {
		internal readonly byte[] buf;

		internal int cnt;

		internal ArrayStream(int max) {
			buf = new byte[max];
		}

		public override void Write(int b) {
			if (cnt == buf.Length) {
				throw new System.IO.IOException();
			}
			buf[cnt++] = (byte)b;
		}

		public override void Write(byte[] b, int off, int len) {
			if (len > buf.Length - cnt) {
				throw new System.IO.IOException();
			}
			JavaSystem.Arraycopy(b, off, buf, cnt, len);
			cnt += len;
		}
	}
}
