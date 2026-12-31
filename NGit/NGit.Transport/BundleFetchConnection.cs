/*
 * Copyright (C) 2009, Constantine Plotnikov <constantine.plotnikov@gmail.com>
 * Copyright (C) 2008-2010, Google Inc.
 * Copyright (C) 2008-2009, Robin Rosenberg <robin.rosenberg@dewire.com>
 * Copyright (C) 2009, Sasa Zivkov <sasa.zivkov@sap.com>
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
using IO = NGit.Util.IO;
using IProgressMonitor = NGit.IProgressMonitor;
using IRef = NGit.IRef;
using JGitText = NGit.Internal.JGitText;
using MissingBundlePrerequisiteException = NGit.Errors.MissingBundlePrerequisiteException;
using MissingObjectException = NGit.Errors.MissingObjectException;
using NullProgressMonitor = NGit.NullProgressMonitor;
using ObjectId = NGit.ObjectId;
using ObjectIdRef = NGit.ObjectIdRef;
using ObjectInserter = NGit.ObjectInserter;
using PackProtocolException = NGit.Errors.PackProtocolException;
using RawParseUtils = NGit.Util.RawParseUtils;
using RevCommit = NGit.Revwalk.RevCommit;
using RevFlag = NGit.Revwalk.RevFlag;
using RevObject = NGit.Revwalk.RevObject;
using RevWalk = NGit.Revwalk.RevWalk;
using TransportException = NGit.Errors.TransportException;

/// <summary>
/// Fetch connection for bundle based classes. It used by
/// instances of <see cref="ITransportBundle"/>
/// </summary>
internal class BundleFetchConnection : BaseFetchConnection {
	private readonly Transport transport;

	internal InputStream bin;

	internal readonly Map<ObjectId, string> prereqs = new HashMap<ObjectId, string>();

	private string lockMessage;

	private IPackLock packLock;

	internal BundleFetchConnection(Transport transportBundle, InputStream src) {
		transport = transportBundle;
		bin = new BufferedInputStream(src);
		try {
			switch (ReadSignature()) {
			case 2:
				ReadBundleV2();
				break;
			default:
				throw new TransportException(transport.uri, JGitText.Get().notABundle);
			}
		}
		catch (TransportException err) {
			Close();
			throw err;
		}
		catch (System.IO.IOException err) {
			Close();
			throw new TransportException(transport.uri, err.Message, err);
		}
		catch (System.Exception err) when (Sharpen.Throwables.IsRuntime(err)) {
			Close();
			throw new TransportException(transport.uri, err.Message, err);
		}
	}

	private int ReadSignature() {
		string rev = ReadLine(new byte[1024]);
		if (ITransportBundle.V2BundleSignature.Equals(rev)) {
			return 2;
		}
		throw new TransportException(transport.uri, JGitText.Get().notABundle);
	}

	private void ReadBundleV2() {
		byte[] hdrbuf = new byte[1024];
		LinkedHashMap<string, IRef> avail = new LinkedHashMap<string, IRef>();
		for (; ; ) {
			string line = ReadLine(hdrbuf);
			if (line.Length == 0) {
				break;
			}
			if (line[0] == '-') {
				ObjectId id = ObjectId.FromString(line.SubstringTo(1, 41));
				string shortDesc = null;
				if (line.Length > 42) {
					shortDesc = line.Substring(42);
				}
				prereqs.Put(id, shortDesc);
				continue;
			}
			string name = line.SubstringTo(41, line.Length);
			ObjectId id_1 = ObjectId.FromString(line.SubstringTo(0, 40));
			IRef prior = avail.Put(name, new ObjectIdRef.Unpeeled(IRef.Storage.Network, name, id_1));
			if (prior != null) {
				throw DuplicateAdvertisement(name);
			}
		}
		Available(avail);
	}

	private PackProtocolException DuplicateAdvertisement(string name) {
		return new PackProtocolException(transport.uri, MessageFormat.Format(JGitText.Get().duplicateAdvertisementsOf, name));
	}

	private string ReadLine(byte[] hdrbuf) {
		StringBuilder line = new StringBuilder();
		bool done = false;
		while (!done) {
			bin.Mark(hdrbuf.Length);
			int cnt = bin.Read(hdrbuf);
			if (cnt < 0) {
				throw new System.IO.EndOfStreamException(JGitText.Get().shortReadOfBlock);
			}
			int lf = 0;
			while (lf < cnt && hdrbuf[lf] != '\n') {
				lf++;
			}
			bin.Reset();
			IO.SkipFully(bin, lf);
			if (lf < cnt && hdrbuf[lf] == '\n') {
				IO.SkipFully(bin, 1);
				done = true;
			}
			line.Append(RawParseUtils.Decode(StandardCharsets.UTF_8, hdrbuf, 0, lf));
		}
		return line.ToString();
	}

	public override bool DidFetchTestConnectivity() {
		return false;
	}

	protected internal override void DoFetch(IProgressMonitor monitor, Collection<IRef> want, Set<ObjectId> have) {
		VerifyPrerequisites();
		try {
			using (ObjectInserter ins = transport.local.NewObjectInserter())
			{
				PackParser parser = ins.NewPackParser(bin);
				parser.AllowThin = true;
				parser.SetObjectChecker(transport.ObjectChecker);
				parser.LockMessage = lockMessage;
				packLock = parser.Parse(NullProgressMonitor.Instance);
				ins.Flush();
			}
		}
		catch (System.IO.IOException err) {
			Close();
			throw new TransportException(transport.uri, err.Message, err);
		}
		catch (System.Exception err) when (Sharpen.Throwables.IsRuntime(err)) {
			Close();
			throw new TransportException(transport.uri, err.Message, err);
		}
	}

	public override void SetPackLockMessage(string message) {
		lockMessage = message;
	}

	public override Collection<IPackLock> PackLocks {
		get {
			if (packLock != null) {
				return Collections.Singleton<IPackLock>(packLock);
			}
			return Collections.EmptyList<IPackLock>();
		}
	}

	private void VerifyPrerequisites() {
		if (prereqs.IsEmpty()) {
			return;
		}
		using (RevWalk rw = new RevWalk(transport.local))
		{
			RevFlag PREREQ = rw.NewFlag("PREREQ");
			//$NON-NLS-1$
			RevFlag SEEN = rw.NewFlag("SEEN");
			//$NON-NLS-1$
			Map<ObjectId, string> missing = new HashMap<ObjectId, string>();
			List<RevObject> commits = new ArrayList<RevObject>();
			foreach (Map.Entry<ObjectId, string> e in prereqs.EntrySet()) {
				ObjectId p = e.GetKey();
				try {
					RevCommit c = rw.ParseCommit(p);
					if (!c.Has(PREREQ)) {
						c.Add(PREREQ);
						commits.Add(c);
					}
				}
				catch (MissingObjectException notFound) {
					missing.Put(p, e.GetValue());
				}
				catch (System.IO.IOException err) {
					throw new TransportException(transport.uri, MessageFormat.Format(JGitText.Get().cannotReadCommit, p.Name()), err);
				}
			}
			if (!missing.IsEmpty()) {
				throw new MissingBundlePrerequisiteException(transport.uri, missing);
			}
			List<IRef> localRefs;
			try {
				localRefs = transport.local.RefDatabase.GetRefs();
			}
			catch (System.IO.IOException e) {
				throw new TransportException(transport.uri, e.Message, e);
			}
			foreach (IRef r in localRefs) {
				try {
					rw.MarkStart(rw.ParseCommit(r.ObjectId));
				}
				catch (System.IO.IOException readError) {
					// If we cannot read the value of the ref skip it.
				}
			}
			int remaining = commits.Size();
			try {
				RevCommit c;
				while ((c = rw.Next()) != null) {
					if (c.Has(PREREQ)) {
						c.Add(SEEN);
						if (--remaining == 0) {
							break;
						}
					}
				}
			}
			catch (System.IO.IOException err) {
				throw new TransportException(transport.uri, JGitText.Get().cannotReadObject, err);
			}
			if (remaining > 0) {
				foreach (RevObject o in commits) {
					if (!o.Has(SEEN)) {
						missing.Put(o, prereqs.Get(o));
					}
				}
				throw new MissingBundlePrerequisiteException(transport.uri, missing);
			}
		}
	}

	public override void Close() {
		if (bin != null) {
			try {
				bin.Close();
			}
			catch (System.IO.IOException ie) {
				// Ignore close failures.
			}
			finally {
				bin = null;
			}
		}
	}
}
