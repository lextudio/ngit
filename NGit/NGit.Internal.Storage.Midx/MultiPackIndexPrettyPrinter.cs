/*
 * Copyright (C) 2025, Google LLC
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal.Storage.Midx;

using Sharpen;
using NB = NGit.Util.NB;
using ObjectId = NGit.ObjectId;

/// <summary>Prints a multipack index file in a human-readable format.</summary>
public class MultiPackIndexPrettyPrinter {
	/// <summary>Writes to out, in human-readable format, the multipack index in rawMidx</summary>
	/// <param name="rawMidx">the bytes of a multipack index</param>
	/// <param name="out">a writer</param>
	public static void PrettyPrint(byte[] rawMidx, PrintWriter @out) {
		// Header (12 bytes)
		@out.Println("[ 0] Magic: " + Strings.New(rawMidx, 0, 4, StandardCharsets.UTF_8));
		@out.Println("[ 4] Version number: " + ((int)(sbyte)rawMidx[4]));
		@out.Println("[ 5] OID version: " + ((int)(sbyte)rawMidx[5]));
		int chunkCount = (sbyte)rawMidx[6];
		@out.Println("[ 6] # of chunks: " + chunkCount);
		@out.Println("[ 7] # of bases: " + ((int)(sbyte)rawMidx[7]));
		int numberOfPacks = NB.DecodeInt32(rawMidx, 8);
		@out.Println("[ 8] # of packs: " + numberOfPacks);
		// Chunk lookup table
		List<MultiPackIndexPrettyPrinter.ChunkSegment> chunkSegments = new ArrayList<MultiPackIndexPrettyPrinter.ChunkSegment>();
		int current = PrintChunkLookup(@out, rawMidx, chunkCount, chunkSegments);
		for (int i = 0; i < chunkSegments.Size() - 1; i++) {
			MultiPackIndexPrettyPrinter.ChunkSegment segment = chunkSegments.Get(i);
			if (current != segment.StartOffset()) {
				throw new System.InvalidOperationException(Strings.Format("We are at byte %d, but segment should start at %d", current, segment.StartOffset()));
			}
			@out.Printf("Starting chunk: %s @ %d%n", segment.ChunkName(), segment.StartOffset());
			switch (segment.ChunkName()) {
			case "OIDF":
				current = PrintOIDF(@out, rawMidx, current);
				break;
			case "OIDL":
				current = PrintOIDL(@out, rawMidx, current, chunkSegments.Get(i + 1).startOffset);
				break;
			case "OOFF":
				current = PrintOOFF(@out, rawMidx, current, chunkSegments.Get(i + 1).startOffset);
				break;
			case "PNAM":
				current = PrintPNAM(@out, rawMidx, current, chunkSegments.Get(i + 1).startOffset);
				break;
			case "RIDX":
				current = PrintRIDX(@out, rawMidx, current, chunkSegments.Get(i + 1).startOffset);
				break;
			default:
				{
					@out.Printf("Skipping %s (don't know how to print it yet)%n", segment.ChunkName());
					current = (int)chunkSegments.Get(i + 1).StartOffset();
				}
				break;
			}
		}
		// Checksum is a SHA-1, use ObjectId to parse it
		@out.Printf("[ %d] Checksum %s%n", current, ObjectId.FromRaw(rawMidx, current).Name());
		@out.Printf("Total size: " + (current + 20));
	}

	private static int PrintChunkLookup(PrintWriter @out, byte[] rawMidx, int chunkCount, List<MultiPackIndexPrettyPrinter.ChunkSegment> chunkSegments) {
		@out.Println("Starting chunk lookup @ 12");
		int current = 12;
		for (int i = 0; i < chunkCount; i++) {
			string chunkName = Strings.New(rawMidx, current, 4, StandardCharsets.UTF_8);
			long offset = NB.DecodeInt64(rawMidx, current + 4);
			@out.Printf("[ %d] |%8s|%8d|%n", current, chunkName, offset);
			current += MultiPackIndexConstants.CHUNK_LOOKUP_WIDTH;
			chunkSegments.Add(new MultiPackIndexPrettyPrinter.ChunkSegment(chunkName, offset));
		}
		string chunkName_1 = "0000";
		long offset_1 = NB.DecodeInt64(rawMidx, current + 4);
		@out.Printf("[ %d] |%8s|%8d|%n", current, chunkName_1, offset_1);
		current += MultiPackIndexConstants.CHUNK_LOOKUP_WIDTH;
		chunkSegments.Add(new MultiPackIndexPrettyPrinter.ChunkSegment(chunkName_1, offset_1));
		return current;
	}

	private static int PrintOIDF(PrintWriter @out, byte[] rawMidx, int start) {
		int current = start;
		for (short i = 0; i < 256; i++) {
			@out.Printf("[ %d] (%02X) %d%n", current, i, NB.DecodeInt32(rawMidx, current));
			current += 4;
		}
		return current;
	}

	private static int PrintOIDL(PrintWriter @out, byte[] rawMidx, int start, long end) {
		int i = start;
		while (i < end) {
			@out.Printf("[ %d] %s%n", i, ObjectId.FromRaw(rawMidx, i).Name());
			i += 20;
		}
		return i;
	}

	private static int PrintOOFF(PrintWriter @out, byte[] rawMidx, int start, long end) {
		int i = start;
		while (i < end) {
			@out.Printf("[ %d] %d %d%n", i, NB.DecodeInt32(rawMidx, i), NB.DecodeInt32(rawMidx, i + 4));
			i += 8;
		}
		return i;
	}

	private static int PrintRIDX(PrintWriter @out, byte[] rawMidx, int start, long end) {
		int i = start;
		while (i < end) {
			@out.Printf("[ %d] %d%n", i, NB.DecodeInt32(rawMidx, i));
			i += 4;
		}
		return (int)end;
	}

	private static int PrintPNAM(PrintWriter @out, byte[] rawMidx, int start, long end) {
		int nameStart = start;
		for (int i = start; i < end; i++) {
			if (rawMidx[i] == 0) {
				@out.Println(Strings.New(rawMidx, nameStart, i - nameStart));
				nameStart = i + 1;
			}
		}
		return (int)end;
	}

	internal sealed class ChunkSegment {
		internal readonly string chunkName;

		internal readonly long startOffset;

		internal ChunkSegment(string chunkName, long startOffset) {
			this.chunkName = chunkName;
			this.startOffset = startOffset;
		}

		/// <returns>chunkName</returns>
		public string ChunkName() {
			return chunkName;
		}

		/// <returns>startOffset</returns>
		public long StartOffset() {
			return startOffset;
		}

		public override bool Equals(object o) {
			if (!(o is MultiPackIndexPrettyPrinter.ChunkSegment)) {
				return false;
			}
			MultiPackIndexPrettyPrinter.ChunkSegment other = (MultiPackIndexPrettyPrinter.ChunkSegment)o;
			return true && Objects.Equals(chunkName, other.chunkName) && Objects.Equals(startOffset, other.startOffset);
		}

		public override int GetHashCode() {
			return Objects.Hash(chunkName, startOffset);
		}

		public override string ToString() {
			return "ChunkSegment[" + "chunkName=" + chunkName + ", startOffset=" + startOffset + "]";
		}
	}
}
