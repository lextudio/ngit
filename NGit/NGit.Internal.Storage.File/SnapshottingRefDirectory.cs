/*
 * Copyright (c) 2023 Qualcomm Innovation Center, Inc.
 * and other copyright owners as documented in the project's IP log.
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal.Storage.File;

using Sharpen;
using IProgressMonitor = NGit.IProgressMonitor;
using IRef = NGit.IRef;
using RefUpdate = NGit.RefUpdate;
using RevWalk = NGit.Revwalk.RevWalk;

/// <summary>Snapshotting write-through cache of a <see cref="RefDirectory"/>.</summary>
/// <remarks>
/// <para>
/// This is intended to be short-term write-through snapshot based cache used in
/// a request scope to avoid re-reading packed-refs on each read and to avoid
/// refreshing paths to a loose ref that has already been refreshed.
/// </para><para>
/// Only use this class when concurrent writes from other requests (not using the
/// same instance of SnapshottingRefDirectory) generally need not be visible to
/// the current request. The exception to this is when such writes would cause
/// writes from this snapshot to fail due to their base ref value being
/// outdated.</para>
/// </remarks>
public class SnapshottingRefDirectory : RefDirectory {
	internal readonly RefDirectory refDb;

	private readonly Set<File> refreshedLooseRefDirs = ConcurrentHashMap.NewKeySet<File>();

	private volatile bool isValid;

	/// <summary>Create a snapshotting write-through cache of a <see cref="RefDirectory"/>.</summary>
	/// <param name="refDb">a reference to the ref database</param>
	internal SnapshottingRefDirectory(RefDirectory refDb) : base(refDb) {
		this.refDb = refDb;
	}

	/// <summary>Lazily initializes and returns a PackedRefList snapshot.</summary>
	/// <remarks>
	/// A newer snapshot will be returned when a ref update is performed using
	/// this <see cref="SnapshottingRefDirectory"/>.
	/// </remarks>
	internal override RefDirectory.PackedRefList GetPackedRefs() {
		if (!isValid) {
			lock (this) {
				if (!isValid) {
					RefreshSnapshot();
				}
			}
		}
		return packedRefs.Get();
	}

	internal override void RefreshPathToLooseRef(Path refPath) {
		for (int i = 1; i < refPath.GetNameCount(); i++) {
			File dir = FileFor(refPath.Subpath(0, i).ToString());
			if (!refreshedLooseRefDirs.Contains(dir)) {
				try {
					using (InputStream stream = Files.NewInputStream(dir.ToPath()))
					{
						// open the dir to refresh attributes (on some NFS clients)
					}
				}
				catch (System.IO.IOException e) {
					break;
					// loose ref may not exist
				}
				finally {
					refreshedLooseRefDirs.Add(dir);
				}
			}
		}
	}

	internal override void Delete(RefDirectoryUpdate update) {
		RefreshSnapshot();
		base.Delete(update);
	}

	public override RefDirectoryUpdate NewUpdate(string name, bool detach) {
		RefreshSnapshot();
		return base.NewUpdate(name, detach);
	}

	public override PackedBatchRefUpdate NewBatchUpdate() {
		return new SnapshottingRefDirectory.SnapshotPackedBatchRefUpdate(this);
	}

	public override PackedBatchRefUpdate NewBatchUpdate(bool shouldLockLooseRefs) {
		return new SnapshottingRefDirectory.SnapshotPackedBatchRefUpdate(this, shouldLockLooseRefs);
	}

	internal override RefDirectoryUpdate NewTemporaryUpdate() {
		RefreshSnapshot();
		return base.NewTemporaryUpdate();
	}

	internal override RefDirectoryUpdate CreateRefDirectoryUpdate(IRef @ref) {
		return new SnapshottingRefDirectory.SnapshotRefDirectoryUpdate(this, @ref);
	}

	internal override RefDirectoryRename CreateRefDirectoryRename(RefDirectoryUpdate from, RefDirectoryUpdate to) {
		return new SnapshottingRefDirectory.SnapshotRefDirectoryRename(from, to);
	}

	internal virtual void InvalidateSnapshot() {
		lock (this) {
			refreshedLooseRefDirs.Clear();
			isValid = false;
		}
	}

	/// <summary>
	/// Refresh our snapshot by calling the underlying RefDirectory's
	/// getPackedRefs().
	/// </summary>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	/// <remarks>
	/// Update the in-memory copy of the underlying RefDirectory's packed-refs to
	/// avoid the overhead of re-reading packed-refs on each new snapshot as the
	/// packed-refs of the underlying RefDirectory may not get updated if most
	/// threads use this snapshot.
	/// </remarks>
	private void RefreshSnapshot() {
		lock (this) {
			CompareAndSetPackedRefs(packedRefs.Get(), refDb.GetPackedRefs());
			isValid = true;
		}
	}

	[Sharpen.JavaName("SupplierThrowsException")]
	internal interface ISupplierThrowsException<out R, E> where E : System.Exception {
		R Call();
	}

	internal sealed class SupplierThrowsExceptionLambda<R, E>(System.Func<R> body) : ISupplierThrowsException<R, E> where E : System.Exception {
		public R Call() {
			return body();
		}
	}

	[Sharpen.JavaName("FunctionThrowsException")]
	internal interface IFunctionThrowsException<A, R, E> where E : System.Exception {
		R Apply(A a);
	}

	internal sealed class FunctionThrowsExceptionLambda<A, R, E>(System.Func<A, R> body) : IFunctionThrowsException<A, R, E> where E : System.Exception {
		public R Apply(A a0) {
			return body(a0);
		}
	}

	[Sharpen.JavaName("TriConsumerThrowsException")]
	internal interface ITriConsumerThrowsException<A1, A2, A3, E> where E : System.Exception {
		void Accept(A1 a1, A2 a2, A3 a3);
	}

	internal sealed class TriConsumerThrowsExceptionLambda<A1, A2, A3, E>(System.Action<A1, A2, A3> body) : ITriConsumerThrowsException<A1, A2, A3, E> where E : System.Exception {
		public void Accept(A1 a0, A2 a1, A3 a2) {
			body(a0, a1, a2);
		}
	}

	private static T InvalidateSnapshotOnError<T>(SnapshottingRefDirectory.ISupplierThrowsException<T, System.IO.IOException> f, SnapshottingRefDirectory refDb) {
		return InvalidateSnapshotOnError<object, T>(new SnapshottingRefDirectory.FunctionThrowsExceptionLambda<object, T, System.IO.IOException>((a) => f.Call()), null, refDb);
	}

	private static R InvalidateSnapshotOnError<A, R>(SnapshottingRefDirectory.IFunctionThrowsException<A, R, System.IO.IOException> f, A a, SnapshottingRefDirectory refDb) {
		try {
			return f.Apply(a);
		}
		catch (System.IO.IOException e) {
			refDb.InvalidateSnapshot();
			throw e;
		}
	}

	private static void InvalidateSnapshotOnError<A1, A2, A3>(SnapshottingRefDirectory.ITriConsumerThrowsException<A1, A2, A3, System.IO.IOException> f, A1 a1, A2 a2, A3 a3, SnapshottingRefDirectory refDb) {
		try {
			f.Accept(a1, a2, a3);
		}
		catch (System.IO.IOException e) {
			refDb.InvalidateSnapshot();
			throw e;
		}
	}

	internal class SnapshotRefDirectoryUpdate : RefDirectoryUpdate {
		internal SnapshotRefDirectoryUpdate(RefDirectory r, IRef @ref) : base(r, @ref) {
		}

		public override RefUpdate.Result ForceUpdate() {
			return SnapshottingRefDirectory.InvalidateSnapshotOnError<RefUpdate.Result>(new SnapshottingRefDirectory.SupplierThrowsExceptionLambda<RefUpdate.Result, System.IO.IOException>(() => this.SuperForceUpdate()), RefDatabase);
		}

		public override RefUpdate.Result Update() {
			return SnapshottingRefDirectory.InvalidateSnapshotOnError<RefUpdate.Result>(new SnapshottingRefDirectory.SupplierThrowsExceptionLambda<RefUpdate.Result, System.IO.IOException>(() => this.SuperUpdate()), RefDatabase);
		}

		public override RefUpdate.Result Update(RevWalk walk) {
			return SnapshottingRefDirectory.InvalidateSnapshotOnError<RevWalk, RefUpdate.Result>(new SnapshottingRefDirectory.FunctionThrowsExceptionLambda<RevWalk, RefUpdate.Result, System.IO.IOException>((a0_) => this.SuperUpdate(a0_)), walk, RefDatabase);
		}

		public override RefUpdate.Result Delete() {
			return SnapshottingRefDirectory.InvalidateSnapshotOnError<RefUpdate.Result>(new SnapshottingRefDirectory.SupplierThrowsExceptionLambda<RefUpdate.Result, System.IO.IOException>(() => this.SuperDelete()), RefDatabase);
		}

		public override RefUpdate.Result Delete(RevWalk walk) {
			return SnapshottingRefDirectory.InvalidateSnapshotOnError<RevWalk, RefUpdate.Result>(new SnapshottingRefDirectory.FunctionThrowsExceptionLambda<RevWalk, RefUpdate.Result, System.IO.IOException>((a0_) => this.SuperDelete(a0_)), walk, RefDatabase);
		}

		public override RefUpdate.Result Link(string target) {
			return SnapshottingRefDirectory.InvalidateSnapshotOnError<string, RefUpdate.Result>(new SnapshottingRefDirectory.FunctionThrowsExceptionLambda<string, RefUpdate.Result, System.IO.IOException>((a0_) => this.SuperLink(a0_)), target, RefDatabase);
		}

		/// <summary>
		/// Invalidate the SnapshottingRefDirectory snapshot after locking the
		/// ref.
		/// </summary>
		/// <param name="name">the name of the reference.</param>
		/// <remarks>
		/// Doing this after locking the ref ensures that the upcoming write is
		/// not based on a cached value.
		/// </remarks>
		protected internal override void DoAfterLocking(string name) {
			RefDatabase.InvalidateSnapshot();
		}

		public override SnapshottingRefDirectory RefDatabase => (SnapshottingRefDirectory)base.RefDatabase;

		internal RefUpdate.Result SuperDelete() {
			return base.Delete();
		}

		internal RefUpdate.Result SuperDelete(RevWalk walk) {
			return base.Delete(walk);
		}

		internal RefUpdate.Result SuperForceUpdate() {
			return base.ForceUpdate();
		}

		internal RefUpdate.Result SuperLink(string target) {
			return base.Link(target);
		}

		internal RefUpdate.Result SuperUpdate() {
			return base.Update();
		}

		internal RefUpdate.Result SuperUpdate(RevWalk walk) {
			return base.Update(walk);
		}
	}

	internal class SnapshotRefDirectoryRename : RefDirectoryRename {
		internal SnapshotRefDirectoryRename(RefDirectoryUpdate src, RefDirectoryUpdate dst) : base(src, dst) {
		}

		public override RefUpdate.Result Rename() {
			return SnapshottingRefDirectory.InvalidateSnapshotOnError<RefUpdate.Result>(new SnapshottingRefDirectory.SupplierThrowsExceptionLambda<RefUpdate.Result, System.IO.IOException>(() => this.SuperRename()), RefDirectory);
		}

		public override SnapshottingRefDirectory RefDirectory => (SnapshottingRefDirectory)base.RefDirectory;

		internal RefUpdate.Result SuperRename() {
			return base.Rename();
		}
	}

	internal class SnapshotPackedBatchRefUpdate : PackedBatchRefUpdate {
		internal SnapshotPackedBatchRefUpdate(RefDirectory refDb) : base(refDb) {
		}

		internal SnapshotPackedBatchRefUpdate(RefDirectory refDb, bool shouldLockLooseRefs) : base(refDb, shouldLockLooseRefs) {
		}

		public override void Execute(RevWalk walk, IProgressMonitor monitor, List<string> options) {
			SnapshottingRefDirectory.InvalidateSnapshotOnError<RevWalk, IProgressMonitor, List<string>>(new SnapshottingRefDirectory.TriConsumerThrowsExceptionLambda<RevWalk, IProgressMonitor, List<string>, System.IO.IOException>((a0_, a1_, a2_) => this.SuperExecute(a0_, a1_, a2_)), walk, monitor, options, RefDatabase);
		}

		internal void SuperExecute(RevWalk walk, IProgressMonitor monitor, List<string> options) {
			base.Execute(walk, monitor, options);
		}

		public override void Execute(RevWalk walk, IProgressMonitor monitor) {
			SnapshottingRefDirectory.InvalidateSnapshotOnError<RevWalk, IProgressMonitor, object>(new SnapshottingRefDirectory.TriConsumerThrowsExceptionLambda<RevWalk, IProgressMonitor, object, System.IO.IOException>((rw, m, a3) => base.Execute(rw, m)), walk, monitor, null, RefDatabase);
		}

		public override SnapshottingRefDirectory RefDatabase => (SnapshottingRefDirectory)base.RefDatabase;
	}
}
