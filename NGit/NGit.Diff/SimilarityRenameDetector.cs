/*
 * Copyright (C) 2010, Google Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Diff;

using Sharpen;
using CanceledException = NGit.Api.Errors.CanceledException;
using FileMode = NGit.FileMode;
using IProgressMonitor = NGit.IProgressMonitor;
using JGitText = NGit.Internal.JGitText;
using NullProgressMonitor = NGit.NullProgressMonitor;
using ObjectLoader = NGit.ObjectLoader;
using PackConfig = NGit.Storage.Pack.PackConfig;

internal class SimilarityRenameDetector {
	/// <summary>Number of bits we need to express an index into src or dst list.</summary>
	/// <remarks>
	/// This must be 28, giving us a limit of 2^28 entries in either list, which
	/// is an insane limit of 536,870,912 file names being considered in a single
	/// rename pass. The other 8 bits are used to store the score, while staying
	/// under 127 so the long doesn't go negative.
	/// </remarks>
	[Sharpen.JavaName("BITS_PER_INDEX")] private const int BitsPerIndex = 28;

	[Sharpen.JavaName("INDEX_MASK")] private const int IndexMask = (1 << BitsPerIndex) - 1;

	[Sharpen.JavaName("SCORE_SHIFT")] private const int ScoreShift = 2 * BitsPerIndex;

	private ContentSource.Pair reader;

	/// <summary>All sources to consider for copies or renames.</summary>
	/// <remarks>
	/// A source is typically a <see cref="DiffEntry.ChangeType.Delete"/> change, but could be
	/// another type when trying to perform copy detection concurrently with
	/// rename detection.
	/// </remarks>
	private List<DiffEntry> srcs;

	/// <summary>All destinations to consider looking for a rename.</summary>
	/// <remarks>
	/// A destination is typically an <see cref="DiffEntry.ChangeType.Add"/>, as the name has
	/// just come into existence, and we want to discover where its initial
	/// content came from.
	/// </remarks>
	private List<DiffEntry> dsts;

	/// <summary>Matrix of all examined file pairs, and their scores.</summary>
	/// <remarks>
	/// <para>
	/// The upper 8 bits of each long stores the score, but the score is bounded
	/// to be in the range (0, 128] so that the highest bit is never set, and all
	/// entries are therefore positive.
	/// </para><para>
	/// List indexes to an element of <c>srcs</c> and <c>dsts</c> are encoded
	/// as the lower two groups of 28 bits, respectively, but the encoding is
	/// inverted, so that 0 is expressed as <c>(1 &lt;&lt; 28) - 1</c>. This sorts
	/// lower list indices later in the matrix, giving precedence to files whose
	/// names sort earlier in the tree.</para>
	/// </remarks>
	private long[] matrix;

	/// <summary>Score a pair must exceed to be considered a rename.</summary>
	private int renameScore = 50;

	/// <summary>
	/// File size threshold (in bytes) for detecting renames. Files larger
	/// than this size will not be processed for renames.
	/// </summary>
	private int bigFileThreshold = PackConfig.DefaultBigFileThreshold;

	/// <summary>Skip content renames for binary files.</summary>
	private bool skipBinaryFiles = false;

	/// <summary>Set if any <see cref="SimilarityIndex.TableFullException"/> occurs.</summary>
	private bool tableOverflow;

	private List<DiffEntry> @out;

	internal SimilarityRenameDetector(ContentSource.Pair reader, List<DiffEntry> srcs, List<DiffEntry> dsts) {
		this.reader = reader;
		this.srcs = srcs;
		this.dsts = dsts;
	}

	internal virtual void SetRenameScore(int score) {
		renameScore = score;
	}

	internal virtual void SetBigFileThreshold(int threshold) {
		bigFileThreshold = threshold;
	}

	internal virtual void SetSkipBinaryFiles(bool value) {
		skipBinaryFiles = value;
	}

	internal virtual void Compute(IProgressMonitor pm) {
		if (pm == null) {
			pm = NullProgressMonitor.Instance;
		}
		pm.BeginTask(JGitText.Get().renamesFindingByContent, 2 * srcs.Size() * dsts.Size());
		int mNext = BuildMatrix(pm);
		@out = new ArrayList<DiffEntry>(JavaMath.Min(mNext, dsts.Size()));
		// Match rename pairs on a first come, first serve basis until
		// we have looked at everything that is above our minimum score.
		//
		for (--mNext; mNext >= 0; mNext--) {
			if (pm.IsCancelled) {
				throw new CanceledException(JGitText.Get().renameCancelled);
			}
			long ent = matrix[mNext];
			int sIdx = SrcFile(ent);
			int dIdx = DstFile(ent);
			DiffEntry s = srcs.Get(sIdx);
			DiffEntry d = dsts.Get(dIdx);
			if (d == null) {
				pm.Update(1);
				continue;
				// was already matched earlier
			}
			DiffEntry.ChangeType type;
			if (s.changeType == DiffEntry.ChangeType.Delete) {
				// First use of this source file. Tag it as a rename so we
				// later know it is already been used as a rename, other
				// matches (if any) will claim themselves as copies instead.
				//
				s.changeType = DiffEntry.ChangeType.Rename;
				type = DiffEntry.ChangeType.Rename;
			}
			else {
				type = DiffEntry.ChangeType.Copy;
			}
			@out.Add(DiffEntry.Pair(type, s, d, Score(ent)));
			dsts.Set(dIdx, null);
			// Claim the destination was matched.
			pm.Update(1);
		}
		srcs = CompactSrcList(srcs);
		dsts = CompactDstList(dsts);
		pm.EndTask();
	}

	internal virtual List<DiffEntry> Matches => @out;

	internal virtual List<DiffEntry> LeftOverSources => srcs;

	internal virtual List<DiffEntry> LeftOverDestinations => dsts;

	internal virtual bool IsTableOverflow => tableOverflow;

	private static List<DiffEntry> CompactSrcList(List<DiffEntry> @in) {
		ArrayList<DiffEntry> r = new ArrayList<DiffEntry>(@in.Size());
		foreach (DiffEntry e in @in) {
			if (e.changeType == DiffEntry.ChangeType.Delete) {
				r.Add(e);
			}
		}
		return r;
	}

	private static List<DiffEntry> CompactDstList(List<DiffEntry> @in) {
		ArrayList<DiffEntry> r = new ArrayList<DiffEntry>(@in.Size());
		foreach (DiffEntry e in @in) {
			if (e != null) {
				r.Add(e);
			}
		}
		return r;
	}

	private int BuildMatrix(IProgressMonitor pm) {
		// Allocate for the worst-case scenario where every pair has a
		// score that we need to consider. We might not need that many.
		//
		matrix = new long[srcs.Size() * dsts.Size()];
		long[] srcSizes = new long[srcs.Size()];
		long[] dstSizes = new long[dsts.Size()];
		BitSet dstTooLarge = null;
		// Consider each pair of files, if the score is above the minimum
		// threshold we need record that scoring in the matrix so we can
		// later find the best matches.
		//
		int mNext = 0;
		for (int srcIdx = 0; srcIdx < srcs.Size(); srcIdx++) {
			DiffEntry srcEnt = srcs.Get(srcIdx);
			if (!IsFile(srcEnt.oldMode)) {
				pm.Update(dsts.Size());
				continue;
			}
			SimilarityIndex s = null;
			for (int dstIdx = 0; dstIdx < dsts.Size(); dstIdx++) {
				if (pm.IsCancelled) {
					throw new CanceledException(JGitText.Get().renameCancelled);
				}
				DiffEntry dstEnt = dsts.Get(dstIdx);
				if (!IsFile(dstEnt.newMode)) {
					pm.Update(1);
					continue;
				}
				if (!RenameDetector.SameType(srcEnt.oldMode, dstEnt.newMode)) {
					pm.Update(1);
					continue;
				}
				if (dstTooLarge != null && dstTooLarge.Get(dstIdx)) {
					pm.Update(1);
					continue;
				}
				long srcSize = srcSizes[srcIdx];
				if (srcSize == 0) {
					srcSize = Size(DiffEntry.Side.Old, srcEnt) + 1;
					srcSizes[srcIdx] = srcSize;
				}
				long dstSize = dstSizes[dstIdx];
				if (dstSize == 0) {
					dstSize = Size(DiffEntry.Side.New, dstEnt) + 1;
					dstSizes[dstIdx] = dstSize;
				}
				long max = JavaMath.Max(srcSize, dstSize);
				long min = JavaMath.Min(srcSize, dstSize);
				if (min * 100 / max < renameScore) {
					// Cannot possibly match, as the file sizes are so different
					pm.Update(1);
					continue;
				}
				if (max > bigFileThreshold) {
					pm.Update(1);
					continue;
				}
				if (s == null) {
					try {
						ObjectLoader loader = reader.Open(DiffEntry.Side.Old, srcEnt);
						if (skipBinaryFiles && SimilarityIndex.IsBinary(loader)) {
							pm.Update(1);
							goto SRC_continue;
						}
						s = Hash(loader);
					}
					catch (SimilarityIndex.TableFullException tableFull) {
						tableOverflow = true;
						goto SRC_continue;
					}
				}
				SimilarityIndex d;
				try {
					ObjectLoader loader = reader.Open(DiffEntry.Side.New, dstEnt);
					if (skipBinaryFiles && SimilarityIndex.IsBinary(loader)) {
						pm.Update(1);
						continue;
					}
					d = Hash(loader);
				}
				catch (SimilarityIndex.TableFullException tableFull) {
					if (dstTooLarge == null) {
						dstTooLarge = new BitSet(dsts.Size());
					}
					dstTooLarge.Set(dstIdx);
					tableOverflow = true;
					pm.Update(1);
					continue;
				}
				int contentScore = s.Score(d, 10000);
				// nameScore returns a value between 0 and 100, but we want it
				// to be in the same range as the content score. This allows it
				// to be dropped into the pretty formula for the final score.
				int nameScore = NameScore(srcEnt.oldPath, dstEnt.newPath) * 100;
				int score = (contentScore * 99 + nameScore * 1) / 10000;
				if (score < renameScore) {
					pm.Update(1);
					continue;
				}
				matrix[mNext++] = Encode(score, srcIdx, dstIdx);
				pm.Update(1);
			}
			SRC_continue: ;
		}
		// Sort everything in the range we populated, which might be the
		// entire matrix, or just a smaller slice if we had some bad low
		// scoring pairs.
		//
		Arrays.Sort(matrix, 0, mNext);
		return mNext;
	}

	internal static int NameScore(string a, string b) {
		int aDirLen = a.LastIndexOfOrdinal('/') + 1;
		int bDirLen = b.LastIndexOfOrdinal('/') + 1;
		int dirMin = JavaMath.Min(aDirLen, bDirLen);
		int dirMax = JavaMath.Max(aDirLen, bDirLen);
		int dirScoreLtr;
		int dirScoreRtl;
		if (dirMax == 0) {
			dirScoreLtr = 100;
			dirScoreRtl = 100;
		}
		else {
			int dirSim = 0;
			for (; dirSim < dirMin; dirSim++) {
				if (a[dirSim] != b[dirSim]) {
					break;
				}
			}
			dirScoreLtr = (dirSim * 100) / dirMax;
			if (dirScoreLtr == 100) {
				dirScoreRtl = 100;
			}
			else {
				for (dirSim = 0; dirSim < dirMin; dirSim++) {
					if (a[aDirLen - 1 - dirSim] != b[bDirLen - 1 - dirSim]) {
						break;
					}
				}
				dirScoreRtl = (dirSim * 100) / dirMax;
			}
		}
		int fileMin = JavaMath.Min(a.Length - aDirLen, b.Length - bDirLen);
		int fileMax = JavaMath.Max(a.Length - aDirLen, b.Length - bDirLen);
		int fileSim = 0;
		for (; fileSim < fileMin; fileSim++) {
			if (a[a.Length - 1 - fileSim] != b[b.Length - 1 - fileSim]) {
				break;
			}
		}
		int fileScore = (fileSim * 100) / fileMax;
		return (((dirScoreLtr + dirScoreRtl) * 25) + (fileScore * 50)) / 100;
	}

	private SimilarityIndex Hash(ObjectLoader objectLoader) {
		SimilarityIndex r = new SimilarityIndex();
		r.Hash(objectLoader);
		r.Sort();
		return r;
	}

	private long Size(DiffEntry.Side side, DiffEntry ent) {
		return reader.Size(side, ent);
	}

	private static int Score(long value) {
		return (int)(value >>> ScoreShift);
	}

	internal static int SrcFile(long value) {
		return DecodeFile(((int)(value >>> BitsPerIndex)) & IndexMask);
	}

	internal static int DstFile(long value) {
		return DecodeFile(((int)value) & IndexMask);
	}

	internal static long Encode(int score, int srcIdx, int dstIdx) {
		return (((long)score) << ScoreShift) | (EncodeFile(srcIdx) << BitsPerIndex) | EncodeFile(dstIdx);
	}

	private static long EncodeFile(int idx) {
		// We invert the index so that the first file in the list sorts
		// later in the table. This permits us to break ties favoring
		// earlier names over later ones.
		//
		return IndexMask - idx;
	}

	private static int DecodeFile(int v) {
		return IndexMask - v;
	}

	private static bool IsFile(FileMode mode) {
		return (mode.Bits & FileMode.TypeMask) == FileMode.TypeFile;
	}
}
