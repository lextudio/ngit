/*
 * Copyright (C) 2008, Shawn O. Pearce <spearce@spearce.org> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Transport;

using Sharpen;
using AnyObjectId = NGit.AnyObjectId;
using Constants = NGit.Constants;
using IProgressMonitor = NGit.IProgressMonitor;
using IRef = NGit.IRef;
using JGitText = NGit.Internal.JGitText;
using ObjectId = NGit.ObjectId;
using ObjectIdRef = NGit.ObjectIdRef;
using PackExt = NGit.Internal.Storage.Pack.PackExt;
using PackFile = NGit.Internal.Storage.File.PackFile;
using PackWriter = NGit.Internal.Storage.Pack.PackWriter;
using RefWriter = NGit.RefWriter;
using Repository = NGit.Repository;
using TransportException = NGit.Errors.TransportException;

/// <summary>Generic push support for dumb transport protocols.</summary>
/// <seealso cref="WalkRemoteObjectDatabase"/>
/// <remarks>
/// <para>
/// Since there are no Git-specific smarts on the remote side of the connection
/// the client side must handle everything on its own. The generic push support
/// requires being able to delete, create and overwrite files on the remote side,
/// as well as create any missing directories (if necessary). Typically this can
/// be handled through an FTP style protocol.
/// </para><para>
/// Objects not on the remote side are uploaded as pack files, using one pack
/// file per invocation. This simplifies the implementation as only two data
/// files need to be written to the remote repository.
/// </para><para>
/// Push support supplied by this class is not multiuser safe. Concurrent pushes
/// to the same repository may yield an inconsistent reference database which may
/// confuse fetch clients.
/// </para><para>
/// A single push is concurrently safe with multiple fetch requests, due to the
/// careful order of operations used to update the repository. Clients fetching
/// may receive transient failures due to short reads on certain files if the
/// protocol does not support atomic file replacement.</para>
/// </remarks>
internal class WalkPushConnection : BaseConnection, IPushConnection {
	/// <summary>The repository this transport pushes out of.</summary>
	private readonly Repository local;

	/// <summary>Location of the remote repository we are writing to.</summary>
	private readonly URIish uri;

	/// <summary>Database connection to the remote repository.</summary>
	internal readonly WalkRemoteObjectDatabase dest;

	/// <summary>The configured transport we were constructed by.</summary>
	private readonly Transport transport;

	/// <summary>Packs already known to reside in the remote repository.</summary>
	/// <remarks>This is a LinkedHashMap to maintain the original order.</remarks>
	private LinkedHashMap<string, string> packNames;

	/// <summary>Complete listing of refs the remote will have after our push.</summary>
	private Map<string, IRef> newRefs;

	/// <summary>Updates which require altering the packed-refs file to complete.</summary>
	/// <remarks>
	/// If this collection is non-empty then any refs listed in <c>newRefs</c>
	/// with a storage class of <see cref="IRef.Storage.Packed"/> will be written.
	/// </remarks>
	private Collection<RemoteRefUpdate> packedRefUpdates;

	internal WalkPushConnection(IWalkTransport walkTransport, WalkRemoteObjectDatabase w) {
		transport = (Transport)walkTransport;
		local = transport.local;
		uri = transport.URI;
		dest = w;
	}

	public virtual void Push(IProgressMonitor monitor, Map<string, RemoteRefUpdate> refUpdates) {
		Push(monitor, refUpdates, null);
	}

	internal sealed class RefWriter_1 : RefWriter {
		internal RefWriter_1(WalkPushConnection outer_, Collection<IRef> base0_) : base(base0_) {
			this.outer_ = outer_;
		}

		protected internal override void WriteFile(string file, byte[] content) {
			outer_.dest.WriteFile(WalkRemoteObjectDatabase.RootDir + file, content);
		}

		internal readonly WalkPushConnection outer_;
	}

	public virtual void Push(IProgressMonitor monitor, Map<string, RemoteRefUpdate> refUpdates, OutputStream @out) {
		MarkStartedOperation();
		packNames = null;
		newRefs = new TreeMap<string, IRef>(RefsMap);
		packedRefUpdates = new ArrayList<RemoteRefUpdate>(refUpdates.Size());
		// Filter the commands and issue all deletes first. This way we
		// can correctly handle a directory being cleared out and a new
		// ref using the directory name being created.
		//
		List<RemoteRefUpdate> updates = new ArrayList<RemoteRefUpdate>();
		foreach (RemoteRefUpdate u in refUpdates.Values()) {
			string n = u.RemoteName;
			if (!n.StartsWithOrdinal("refs/") || !Repository.IsValidRefName(n)) {
				//$NON-NLS-1$
				u.SetStatus(RemoteRefUpdate.Status.RejectedOtherReason);
				u.SetMessage(JGitText.Get().funnyRefname);
				continue;
			}
			if (AnyObjectId.IsEqual(ObjectId.ZeroId(), u.NewObjectId)) {
				DeleteCommand(u);
			}
			else {
				updates.Add(u);
			}
		}
		// If we have any updates we need to upload the objects first, to
		// prevent creating refs pointing at non-existent data. Then we
		// can update the refs, and the info-refs file for dumb transports.
		//
		if (!updates.IsEmpty()) {
			Sendpack(updates, monitor);
		}
		foreach (RemoteRefUpdate u in updates) {
			UpdateCommand(u);
		}
		// Is this a new repository? If so we should create additional
		// metadata files so it is properly initialized during the push.
		//
		if (!updates.IsEmpty() && IsNewRepository()) {
			CreateNewRepository(updates);
		}
		RefWriter refWriter = new RefWriter_1(this, newRefs.Values());
		if (!packedRefUpdates.IsEmpty()) {
			try {
				refWriter.WritePackedRefs();
				foreach (RemoteRefUpdate u in packedRefUpdates) {
					u.SetStatus(RemoteRefUpdate.Status.Ok);
				}
			}
			catch (System.IO.IOException err) {
				foreach (RemoteRefUpdate u in packedRefUpdates) {
					u.SetStatus(RemoteRefUpdate.Status.RejectedOtherReason);
					u.SetMessage(err.Message);
				}
				throw new TransportException(uri, JGitText.Get().failedUpdatingRefs, err);
			}
		}
		try {
			refWriter.WriteInfoRefs();
		}
		catch (System.IO.IOException err) {
			throw new TransportException(uri, JGitText.Get().failedUpdatingRefs, err);
		}
	}

	public override void Close() {
		dest.Close();
	}

	private void Sendpack(List<RemoteRefUpdate> updates, IProgressMonitor monitor) {
		PackFile pack = null;
		PackFile idx = null;
		try {
			using (PackWriter writer = new PackWriter(transport.PackConfig, local.NewObjectReader()))
			{
				Set<ObjectId> need = new HashSet<ObjectId>();
				Set<ObjectId> have = new HashSet<ObjectId>();
				foreach (RemoteRefUpdate r in updates) {
					need.Add(r.NewObjectId);
				}
				foreach (IRef r in Refs) {
					have.Add(r.ObjectId);
					if (r.PeeledObjectId != null) {
						have.Add(r.PeeledObjectId);
					}
				}
				writer.PreparePack(monitor, need, have);
				// We don't have to continue further if the pack will
				// be an empty pack, as the remote has all objects it
				// needs to complete this change.
				//
				if (writer.ObjectCount == 0) {
					return;
				}
				packNames = new LinkedHashMap<string, string>();
				foreach (string n in dest.GetPackNames()) {
					packNames.Put(n, n);
				}
				File packDir = new File("pack");
				//$NON-NLS-1$
				pack = new PackFile(packDir, writer.ComputeName(), PackExt.Pack);
				idx = pack.Create(PackExt.Index);
				if (packNames.Remove(pack.GetName()) != null) {
					// The remote already contains this pack. We should
					// remove the index before overwriting to prevent bad
					// offsets from appearing to clients.
					//
					dest.WriteInfoPacks(packNames.KeySet());
					dest.DeleteFile(SanitizedPath(idx));
				}
				// Write the pack file, then the index, as readers look the
				// other direction (index, then pack file).
				//
				string wt = "Put " + pack.GetName().SubstringTo(0, 12);
				//$NON-NLS-1$
				using (OutputStream os = new BufferedOutputStream(dest.WriteFile(SanitizedPath(pack), monitor, wt + "." + pack.PackExt.Extension)))
				{
					//$NON-NLS-1$
					writer.WritePack(monitor, monitor, os);
				}
				using (OutputStream os = new BufferedOutputStream(dest.WriteFile(SanitizedPath(idx), monitor, wt + "." + idx.PackExt.Extension)))
				{
					//$NON-NLS-1$
					writer.WriteIndex(os);
				}
				// Record the pack at the start of the pack info list. This
				// way clients are likely to consult the newest pack first,
				// and discover the most recent objects there.
				//
				ArrayList<string> infoPacks = new ArrayList<string>();
				infoPacks.Add(pack.GetName());
				infoPacks.AddAll(packNames.KeySet());
				dest.WriteInfoPacks(infoPacks);
			}
		}
		catch (System.IO.IOException err) {
			SafeDelete(idx);
			SafeDelete(pack);
			throw new TransportException(uri, JGitText.Get().cannotStoreObjects, err);
		}
	}

	private void SafeDelete(File path) {
		if (path != null) {
			try {
				dest.DeleteFile(SanitizedPath(path));
			}
			catch (System.IO.IOException cleanupFailure) {
				// Ignore the deletion failure. We probably are
				// already failing and were just trying to pick
				// up after ourselves.
			}
		}
	}

	private void DeleteCommand(RemoteRefUpdate u) {
		IRef r = newRefs.Remove(u.RemoteName);
		if (r == null) {
			// Already gone.
			//
			u.SetStatus(RemoteRefUpdate.Status.Ok);
			return;
		}
		if (r.GetStorage().IsPacked) {
			packedRefUpdates.Add(u);
		}
		if (r.GetStorage().IsLoose) {
			try {
				dest.DeleteRef(u.RemoteName);
				u.SetStatus(RemoteRefUpdate.Status.Ok);
			}
			catch (System.IO.IOException e) {
				u.SetStatus(RemoteRefUpdate.Status.RejectedOtherReason);
				u.SetMessage(e.Message);
			}
		}
		try {
			dest.DeleteRefLog(u.RemoteName);
		}
		catch (System.IO.IOException e) {
			u.SetStatus(RemoteRefUpdate.Status.RejectedOtherReason);
			u.SetMessage(e.Message);
		}
	}

	private void UpdateCommand(RemoteRefUpdate u) {
		try {
			dest.WriteRef(u.RemoteName, u.NewObjectId);
			newRefs.Put(u.RemoteName, new ObjectIdRef.Unpeeled(IRef.Storage.Loose, u.RemoteName, u.NewObjectId));
			u.SetStatus(RemoteRefUpdate.Status.Ok);
		}
		catch (System.IO.IOException e) {
			u.SetStatus(RemoteRefUpdate.Status.RejectedOtherReason);
			u.SetMessage(e.Message);
		}
	}

	private bool IsNewRepository() {
		return RefsMap.IsEmpty() && packNames != null && packNames.IsEmpty();
	}

	private void CreateNewRepository(List<RemoteRefUpdate> updates) {
		try {
			string @ref = "ref: " + PickHEAD(updates) + "\n";
			//$NON-NLS-1$ //$NON-NLS-2$
			byte[] bytes = Constants.Encode(@ref);
			dest.WriteFile(WalkRemoteObjectDatabase.RootDir + Constants.Head, bytes);
		}
		catch (System.IO.IOException e) {
			throw new TransportException(uri, JGitText.Get().cannotCreateHEAD, e);
		}
		try {
			string config = "[core]\n" + "\trepositoryformatversion = 0\n";
			//$NON-NLS-1$
			byte[] bytes = Constants.Encode(config);
			dest.WriteFile(WalkRemoteObjectDatabase.RootDir + Constants.Config, bytes);
		}
		catch (System.IO.IOException e) {
			throw new TransportException(uri, JGitText.Get().cannotCreateConfig, e);
		}
	}

	private static string PickHEAD(List<RemoteRefUpdate> updates) {
		// Try to use master if the user is pushing that, it is the
		// default branch and is likely what they want to remain as
		// the default on the new remote.
		//
		foreach (RemoteRefUpdate u in updates) {
			string n = u.RemoteName;
			if (n.Equals(Constants.RHeads + Constants.Master)) {
				return n;
			}
		}
		// Pick any branch, under the assumption the user pushed only
		// one to the remote side.
		//
		foreach (RemoteRefUpdate u in updates) {
			string n = u.RemoteName;
			if (n.StartsWithOrdinal(Constants.RHeads)) {
				return n;
			}
		}
		return updates.Get(0).RemoteName;
	}

	private static string SanitizedPath(File file) {
		string path = file.GetPath();
		if (File.separatorChar != '/') {
			path = path.Replace(File.separatorChar, '/');
		}
		return path;
	}
}
