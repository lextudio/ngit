/*
 * Copyright (C) 2011, 2022 Google Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal.Storage.Dfs;

using Sharpen;
using ObjectId = NGit.ObjectId;
using PackExt = NGit.Internal.Storage.Pack.PackExt;

/// <summary>Git repository stored entirely in the local process memory.</summary>
/// <remarks>
/// <para>
/// This implementation builds on the DFS repository by storing all reference and
/// object data in the local process. It is not very efficient and exists only
/// for unit testing and small experiments.
/// </para><para>
/// The repository is thread-safe. Memory used is released only when this object
/// is garbage collected. Closing the repository has no impact on its memory.</para>
/// </remarks>
public class InMemoryRepository : DfsRepository {
	/// <summary>Builder for in-memory repositories.</summary>
	public class Builder : DfsRepositoryBuilder {
		public override InMemoryRepository Build() {
			return new InMemoryRepository(this);
		}
	}

	internal static readonly AtomicInteger packId = new AtomicInteger();

	private readonly InMemoryRepository.MemObjDatabase objdb;

	private readonly InMemoryRepository.MemRefDatabase refdb;

	private string gitwebDescription;

	/// <summary>Initialize a new in-memory repository.</summary>
	/// <param name="repoDesc">description of the repository.</param>
	public InMemoryRepository(DfsRepositoryDescription repoDesc) : this((InMemoryRepository.Builder)(new InMemoryRepository.Builder()).SetRepositoryDescription(repoDesc)) {
	}

	internal InMemoryRepository(InMemoryRepository.Builder builder) : base(builder) {
		objdb = new InMemoryRepository.MemObjDatabase(this);
		refdb = CreateRefDatabase();
	}

	/// <summary>Creates a new in-memory ref database.</summary>
	/// <returns>a new in-memory reference database.</returns>
	protected internal virtual InMemoryRepository.MemRefDatabase CreateRefDatabase() {
		return new InMemoryRepository.MemRefDatabase(this);
	}

	public override InMemoryRepository.MemObjDatabase ObjectDatabase => objdb;

	public override global::NGit.RefDatabase RefDatabase => refdb;

	/// <summary>Enable (or disable) the atomic reference transaction support.</summary>
	/// <param name="atomic">whether to use atomic reference transaction support</param>
	/// <remarks>Useful for testing atomic support enabled or disabled.</remarks>
	public virtual void SetPerformsAtomicTransactions(bool atomic) {
		refdb.performsAtomicTransactions = atomic;
	}

	public override string GitwebDescription {
		get {
			return gitwebDescription;
		}
		set {
			gitwebDescription = value;
		}
	}

	/// <summary>DfsObjDatabase used by InMemoryRepository.</summary>
	public class MemObjDatabase : DfsObjDatabase {
		internal List<DfsPackDescription> packs = new ArrayList<DfsPackDescription>();

		internal int blockSize;

		internal Set<ObjectId> shallowCommits = Collections.EmptySet<ObjectId>();

		internal MemObjDatabase(DfsRepository repo) : base(repo, new DfsReaderOptions()) {
		}

		/// <summary>Set readable channel block size</summary>
		/// <param name="blockSize">force a different block size for testing.</param>
		public virtual void SetReadableChannelBlockSizeForTest(int blockSize) {
			this.blockSize = blockSize;
		}

		protected internal override List<DfsPackDescription> ListPacks() {
			lock (this) {
				return packs;
			}
		}

		protected internal override DfsPackDescription NewPack(DfsObjDatabase.PackSource source) {
			int id = packId.IncrementAndGet();
			return new InMemoryRepository.MemPack("pack-" + id + "-" + source.Name(), Repository.Description, source);
		}

		protected internal override void CommitPackImpl(Collection<DfsPackDescription> desc, Collection<DfsPackDescription> replace) {
			lock (this) {
				List<DfsPackDescription> n;
				n = new ArrayList<DfsPackDescription>(desc.Size() + packs.Size());
				n.AddAll(desc);
				n.AddAll(packs);
				if (replace != null) {
					n.RemoveAll(replace);
					MidxDescList midxs = MidxDescList.Create(packs.Stream().Filter(new PredicateLambda<DfsPackDescription>((p) => p.HasFileExt(PackExt.MultiPackIndex))).Collect<List<DfsPackDescription>, object>(Collectors.ToUnmodifiableList<DfsPackDescription>()));
					Set<DfsPackDescription> affectedMidxs = midxs.FindAllCoveringMidxs(replace);
					n.RemoveAll(affectedMidxs);
				}
				packs = n;
				ClearCache();
			}
		}

		protected internal override void RollbackPack(Collection<DfsPackDescription> desc) {
			// Do nothing. Pack is not recorded until commitPack.
		}

		protected internal override IReadableChannel OpenFile(DfsPackDescription desc, PackExt ext) {
			InMemoryRepository.MemPack memPack = (InMemoryRepository.MemPack)desc;
			byte[] file = memPack.Get(ext);
			if (file == null) {
				throw new System.IO.FileNotFoundException(desc.GetFileName(ext));
			}
			return new InMemoryRepository.ByteArrayReadableChannel(file, blockSize);
		}

		internal sealed class Out_1 : InMemoryRepository.Out {
			internal Out_1(InMemoryRepository.MemObjDatabase outer_, InMemoryRepository.MemPack val_memPack, PackExt val_ext) {
				this.outer_ = outer_;
				this.val_memPack = val_memPack;
				this.val_ext = val_ext;
			}

			public override void Flush() {
				val_memPack.Put(val_ext, Data);
			}

			internal readonly InMemoryRepository.MemPack val_memPack;

			internal readonly PackExt val_ext;

			internal readonly InMemoryRepository.MemObjDatabase outer_;
		}

		protected internal override DfsOutputStream WriteFile(DfsPackDescription desc, PackExt ext) {
			InMemoryRepository.MemPack memPack = (InMemoryRepository.MemPack)desc;
			return new Out_1(this, memPack, ext);
		}

		public override Set<ObjectId> ShallowCommits {
			get {
				return shallowCommits;
			}
			set {
				this.shallowCommits = value;
			}
		}

		public override long ApproximateObjectCount {
			get {
				long count = 0;
				foreach (DfsPackDescription p in packs) {
					count += p.ObjectCount;
				}
				return count;
			}
		}
	}

	internal class MemPack : DfsPackDescription {
		internal readonly byte[][] fileMap = new byte[PackExt.Values().Length][];

		internal MemPack(string name, DfsRepositoryDescription repoDesc, DfsObjDatabase.PackSource source) : base(repoDesc, name, source) {
		}

		internal virtual void Put(PackExt ext, byte[] data) {
			fileMap[ext.Position] = data;
		}

		internal virtual byte[] Get(PackExt ext) {
			return fileMap[ext.Position];
		}
	}

	internal abstract class Out : DfsOutputStream {
		internal readonly ByteArrayOutputStream dst = new ByteArrayOutputStream();

		internal byte[] data;

		public override void Write(byte[] buf, int off, int len) {
			data = null;
			dst.Write(buf, off, len);
		}

		public override int Read(long position, ByteBuffer buf) {
			byte[] d = Data;
			int n = JavaMath.Min(buf.Remaining(), d.Length - (int)position);
			if (n == 0) {
				return -1;
			}
			buf.Put(d, (int)position, n);
			return n;
		}

		internal virtual byte[] Data {
			get {
				if (data == null) {
					data = dst.ToByteArray();
				}
				return data;
			}
		}

		public abstract override void Flush();

		public override void Close() {
			Flush();
		}
	}

	internal class ByteArrayReadableChannel : IReadableChannel {
		internal readonly byte[] data;

		internal readonly int blockSize;

		internal int position;

		internal bool open = true;

		internal ByteArrayReadableChannel(byte[] buf, int blockSize) {
			data = buf;
			this.blockSize = blockSize;
		}

		public virtual int Read(ByteBuffer dst) {
			int n = JavaMath.Min(dst.Remaining(), data.Length - position);
			if (n == 0) {
				return -1;
			}
			dst.Put(data, position, n);
			position += n;
			return n;
		}

		public virtual void Close() {
			open = false;
		}

		public virtual bool IsOpen() {
			return open;
		}

		public virtual long Position() {
			return position;
		}

		public virtual void Position(long newPosition) {
			position = (int)newPosition;
		}

		public virtual long Size() {
			return data.Length;
		}

		public virtual int BlockSize() {
			return blockSize;
		}

		public virtual void SetReadAheadBytes(int b) {
			// Unnecessary on a byte array.
		}
	}

	/// <summary>DfsRefDatabase used by InMemoryRepository.</summary>
	protected internal class MemRefDatabase : DfsReftableDatabase {
		internal bool performsAtomicTransactions = true;

		/// <summary>Initialize a new in-memory ref database.</summary>
		protected internal MemRefDatabase(InMemoryRepository outer_) : base(outer_) {
			this.outer_ = outer_;
		}

		public override global::NGit.Internal.Storage.Reftable.ReftableConfig ReftableConfig {
			get {
				global::NGit.Internal.Storage.Reftable.ReftableConfig cfg = new global::NGit.Internal.Storage.Reftable.ReftableConfig();
				cfg.IsAlignBlocks = false;
				cfg.IsIndexObjects = false;
				cfg.FromConfig(Repository.GetConfig());
				return cfg;
			}
		}

		public override bool PerformsAtomicTransactions() {
			return performsAtomicTransactions;
		}

		internal readonly InMemoryRepository outer_;
	}
}
