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
using RefDatabase = NGit.RefDatabase;
using ReftableConfig = NGit.Internal.Storage.Reftable.ReftableConfig;

/*
 * Git repository stored entirely in the local process memory.
 * <p>
 * This implementation builds on the DFS repository by storing all reference and
 * object data in the local process. It is not very efficient and exists only
 * for unit testing and small experiments.
 * <p>
 * The repository is thread-safe. Memory used is released only when this object
 * is garbage collected. Closing the repository has no impact on its memory.
 */
public class InMemoryRepository : DfsRepository {
	/* Builder for in-memory repositories. */
	public class Builder : DfsRepositoryBuilder {
		public override InMemoryRepository Build() {
			return new InMemoryRepository(this);
		}
	}

	internal static readonly AtomicInteger packId = new AtomicInteger();

	private readonly InMemoryRepository.MemObjDatabase objdb;

	private readonly InMemoryRepository.MemRefDatabase refdb;

	private string gitwebDescription;

	/*
	 * Initialize a new in-memory repository.
	 *
	 * @param repoDesc
	 *            description of the repository.
	 */
	public InMemoryRepository(DfsRepositoryDescription repoDesc) : this((InMemoryRepository.Builder)(new InMemoryRepository.Builder()).SetRepositoryDescription(repoDesc)) {
	}

	internal InMemoryRepository(InMemoryRepository.Builder builder) : base(builder) {
		objdb = new InMemoryRepository.MemObjDatabase(this);
		refdb = CreateRefDatabase();
	}

	/*
	 * Creates a new in-memory ref database.
	 *
	 * @return a new in-memory reference database.
	 */
	protected internal virtual InMemoryRepository.MemRefDatabase CreateRefDatabase() {
		return new InMemoryRepository.MemRefDatabase(this);
	}

	public override InMemoryRepository.MemObjDatabase GetObjectDatabase() {
		return objdb;
	}

	public override RefDatabase GetRefDatabase() {
		return refdb;
	}

	/*
	 * Enable (or disable) the atomic reference transaction support.
	 * <p>
	 * Useful for testing atomic support enabled or disabled.
	 *
	 * @param atomic
	 *            whether to use atomic reference transaction support
	 */
	public virtual void SetPerformsAtomicTransactions(bool atomic) {
		refdb.performsAtomicTransactions = atomic;
	}

	public override string GetGitwebDescription() {
		return gitwebDescription;
	}

	public override void SetGitwebDescription(string d) {
		gitwebDescription = d;
	}

	/* DfsObjDatabase used by InMemoryRepository. */
	public class MemObjDatabase : DfsObjDatabase {
		internal List<DfsPackDescription> packs = new ArrayList<DfsPackDescription>();

		internal int blockSize;

		internal Set<ObjectId> shallowCommits = Collections.EmptySet<ObjectId>();

		internal MemObjDatabase(DfsRepository repo) : base(repo, new DfsReaderOptions()) {
		}

		/*
		 * Set readable channel block size
		 *
		 * @param blockSize
		 *            force a different block size for testing.
		 */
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
			return new InMemoryRepository.MemPack("pack-" + id + "-" + source.Name(), GetRepository().GetDescription(), source);
		}

		protected internal override void CommitPackImpl(Collection<DfsPackDescription> desc, Collection<DfsPackDescription> replace) {
			lock (this) {
				List<DfsPackDescription> n;
				n = new ArrayList<DfsPackDescription>(desc.Size() + packs.Size());
				n.AddAll(desc);
				n.AddAll(packs);
				if (replace != null) {
					n.RemoveAll(replace);
					MidxDescList midxs = MidxDescList.Create(packs.Stream().Filter(new PredicateLambda<DfsPackDescription>((p) => p.HasFileExt(PackExt.MULTI_PACK_INDEX))).Collect<List<DfsPackDescription>, object>(Collectors.ToUnmodifiableList<DfsPackDescription>()));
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

		protected internal override ReadableChannel OpenFile(DfsPackDescription desc, PackExt ext) {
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
				val_memPack.Put(val_ext, GetData());
			}

			internal readonly InMemoryRepository.MemPack val_memPack;

			internal readonly PackExt val_ext;

			internal readonly InMemoryRepository.MemObjDatabase outer_;
		}

		protected internal override DfsOutputStream WriteFile(DfsPackDescription desc, PackExt ext) {
			InMemoryRepository.MemPack memPack = (InMemoryRepository.MemPack)desc;
			return new Out_1(this, memPack, ext);
		}

		public override Set<ObjectId> GetShallowCommits() {
			return shallowCommits;
		}

		public override void SetShallowCommits(Set<ObjectId> shallowCommits) {
			this.shallowCommits = shallowCommits;
		}

		public override long GetApproximateObjectCount() {
			long count = 0;
			foreach (DfsPackDescription p in packs) {
				count += p.GetObjectCount();
			}
			return count;
		}
	}

	internal class MemPack : DfsPackDescription {
		internal readonly byte[][] fileMap = new byte[PackExt.Values().Length][];

		internal MemPack(string name, DfsRepositoryDescription repoDesc, DfsObjDatabase.PackSource source) : base(repoDesc, name, source) {
		}

		internal virtual void Put(PackExt ext, byte[] data) {
			fileMap[ext.GetPosition()] = data;
		}

		internal virtual byte[] Get(PackExt ext) {
			return fileMap[ext.GetPosition()];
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
			byte[] d = GetData();
			int n = JavaMath.Min(buf.Remaining(), d.Length - (int)position);
			if (n == 0) {
				return -1;
			}
			buf.Put(d, (int)position, n);
			return n;
		}

		internal virtual byte[] GetData() {
			if (data == null) {
				data = dst.ToByteArray();
			}
			return data;
		}

		public abstract override void Flush();

		public override void Close() {
			Flush();
		}
	}

	internal class ByteArrayReadableChannel : ReadableChannel {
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

	/* DfsRefDatabase used by InMemoryRepository. */
	protected internal class MemRefDatabase : DfsReftableDatabase {
		internal bool performsAtomicTransactions = true;

		/* Initialize a new in-memory ref database. */
		protected internal MemRefDatabase(InMemoryRepository outer_) : base(outer_) {
			this.outer_ = outer_;
		}

		public override ReftableConfig GetReftableConfig() {
			ReftableConfig cfg = new ReftableConfig();
			cfg.SetAlignBlocks(false);
			cfg.SetIndexObjects(false);
			cfg.FromConfig(GetRepository().GetConfig());
			return cfg;
		}

		public override bool PerformsAtomicTransactions() {
			return performsAtomicTransactions;
		}

		internal readonly InMemoryRepository outer_;
	}
}
