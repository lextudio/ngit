/*
 * Copyright (C) 2017, 2022 Markus Duft <markus.duft@ssi-schaefer.com> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Lfs;

using Sharpen;
using AnyObjectId = NGit.AnyObjectId;
using Constants = NGit.Constants;
using CorruptMediaFile = NGit.Lfs.Errors.CorruptMediaFile;
using HttpConnection = NGit.Transport.Http.HttpConnection;
using HttpSupport = NGit.Util.HttpSupport;
using LfsConnectionFactory = NGit.Lfs.Internal.LfsConnectionFactory;
using LfsText = NGit.Lfs.Internal.LfsText;
using ObjectId = NGit.ObjectId;
using ObjectReader = NGit.ObjectReader;
using ObjectWalk = NGit.Revwalk.ObjectWalk;
using PrePushHook = NGit.Hooks.PrePushHook;
using Ref = NGit.Ref;
using RefDatabase = NGit.RefDatabase;
using RemoteRefUpdate = NGit.Transport.RemoteRefUpdate;
using Repository = NGit.Repository;
using RevObject = NGit.Revwalk.RevObject;

/*
 * Pre-push hook that handles uploading LFS artefacts.
 *
 * @since 4.11
 */
public class LfsPrePushHook : PrePushHook {
	private const string EMPTY = "";

	//$NON-NLS-1$
	private Collection<RemoteRefUpdate> refs;

	/*
	 * @param repo
	 *            the repository
	 * @param outputStream
	 *            not used by this implementation
	 */
	public LfsPrePushHook(Repository repo, PrintStream outputStream) : base(repo, outputStream) {
	}

	/*
	 * @param repo
	 *            the repository
	 * @param outputStream
	 *            not used by this implementation
	 * @param errorStream
	 *            not used by this implementation
	 * @since 5.6
	 */
	public LfsPrePushHook(Repository repo, PrintStream outputStream, PrintStream errorStream) : base(repo, outputStream, errorStream) {
	}

	public override void SetRefs(Collection<RemoteRefUpdate> toRefs) {
		this.refs = toRefs;
	}

	public override string Call() {
		Set<LfsPointer> toPush = FindObjectsToPush();
		if (toPush.IsEmpty()) {
			return EMPTY;
		}
		HttpConnection api = LfsConnectionFactory.GetLfsConnection(GetRepository(), HttpSupport.METHOD_POST, Protocol.OPERATION_UPLOAD);
		if (!IsDryRun()) {
			Map<string, LfsPointer> oid2ptr = RequestBatchUpload(api, toPush);
			UploadContents(api, oid2ptr);
		}
		return EMPTY;
	}

	private Set<LfsPointer> FindObjectsToPush() {
		Set<LfsPointer> toPush = new TreeSet<LfsPointer>();
		using (ObjectWalk walk = new ObjectWalk(GetRepository()))
		{
			foreach (RemoteRefUpdate up in refs) {
				if (up.IsDelete()) {
					continue;
				}
				walk.SetRewriteParents(false);
				ExcludeRemoteRefs(walk);
				walk.MarkStart(walk.ParseCommit(up.GetNewObjectId()));
				while (walk.Next() != null) {
					// walk all commits to populate objects
				}
				FindLfsPointers(toPush, walk);
			}
		}
		return toPush;
	}

	private static void FindLfsPointers(Set<LfsPointer> toPush, ObjectWalk walk) {
		RevObject obj;
		ObjectReader r = walk.GetObjectReader();
		while ((obj = walk.NextObject()) != null) {
			if (obj.GetType() == Constants.OBJ_BLOB && GetObjectSize(r, obj) < LfsPointer.SIZE_THRESHOLD) {
				LfsPointer ptr = LoadLfsPointer(r, obj);
				if (ptr != null) {
					toPush.Add(ptr);
				}
			}
		}
	}

	private static long GetObjectSize(ObjectReader r, RevObject obj) {
		return r.GetObjectSize(obj.GetId(), Constants.OBJ_BLOB);
	}

	private static LfsPointer LoadLfsPointer(ObjectReader r, AnyObjectId obj) {
		using (InputStream @is = r.Open(obj, Constants.OBJ_BLOB).OpenStream())
		{
			return LfsPointer.ParseLfsPointer(@is);
		}
	}

	private void ExcludeRemoteRefs(ObjectWalk walk) {
		RefDatabase refDatabase = GetRepository().GetRefDatabase();
		List<Ref> remoteRefs = refDatabase.GetRefsByPrefix(Remote());
		foreach (Ref r in remoteRefs) {
			ObjectId oid = r.GetPeeledObjectId();
			if (oid == null) {
				oid = r.GetObjectId();
			}
			if (oid == null) {
				// ignore (e.g. symbolic, ...)
				continue;
			}
			RevObject o = walk.ParseAny(oid);
			if (o.GetType() == Constants.OBJ_COMMIT || o.GetType() == Constants.OBJ_TAG) {
				walk.MarkUninteresting(o);
			}
		}
	}

	private string Remote() {
		string remoteName = GetRemoteName() == null ? Constants.DEFAULT_REMOTE_NAME : GetRemoteName();
		return Constants.R_REMOTES + remoteName;
	}

	private Map<string, LfsPointer> RequestBatchUpload(HttpConnection api, Set<LfsPointer> toPush) {
		LfsPointer[] res = toPush.ToArray<LfsPointer>(new LfsPointer[0]);
		Map<string, LfsPointer> oidStr2ptr = new HashMap<string, LfsPointer>();
		foreach (LfsPointer p in res) {
			oidStr2ptr.Put(p.GetOid().Name(), p);
		}
		Gson gson = Protocol.Gson();
		api.GetOutputStream().Write(gson.ToJson(LfsConnectionFactory.ToRequest(Protocol.OPERATION_UPLOAD, res)).GetBytes(StandardCharsets.UTF_8));
		int responseCode = api.GetResponseCode();
		if (responseCode != HttpConnection.HTTP_OK) {
			throw new System.IO.IOException(MessageFormat.Format(LfsText.Get().serverFailure, api.GetURL(), Integer.ValueOf(responseCode)));
		}
		return oidStr2ptr;
	}

	private void UploadContents(HttpConnection api, Map<string, LfsPointer> oid2ptr) {
		using (JsonReader reader = new JsonReader(new InputStreamReader(api.GetInputStream(), StandardCharsets.UTF_8)))
		{
			foreach (Protocol.ObjectInfo o in ParseObjects(reader)) {
				if (o.actions == null) {
					continue;
				}
				LfsPointer ptr = oid2ptr.Get(o.oid);
				if (ptr == null) {
					// received an object we didn't request
					continue;
				}
				Protocol.Action uploadAction = o.actions.Get(Protocol.OPERATION_UPLOAD);
				if (uploadAction == null || uploadAction.href == null) {
					continue;
				}
				Lfs lfs = new Lfs(GetRepository());
				Path path = lfs.GetMediaFile(ptr.GetOid());
				if (!Files.Exists(path)) {
					throw new System.IO.IOException(MessageFormat.Format(LfsText.Get().missingLocalObject, path));
				}
				UploadFile(o, uploadAction, path);
			}
		}
	}

	private List<Protocol.ObjectInfo> ParseObjects(JsonReader reader) {
		Gson gson = new Gson();
		Protocol.Response resp = gson.FromJson<Protocol.Response>(reader, typeof(Protocol.Response));
		return resp.objects;
	}

	private void UploadFile(Protocol.ObjectInfo o, Protocol.Action uploadAction, Path path) {
		HttpConnection contentServer = LfsConnectionFactory.GetLfsContentConnection(GetRepository(), uploadAction, HttpSupport.METHOD_PUT);
		contentServer.SetDoOutput(true);
		contentServer.SetChunkedStreamingMode(256 << 10);
		using (OutputStream @out = contentServer.GetOutputStream())
		{
			long size = Files.Copy(path, @out);
			if (size != o.size) {
				throw new CorruptMediaFile(path, o.size, size);
			}
		}
		int responseCode = contentServer.GetResponseCode();
		if (responseCode != HttpConnection.HTTP_OK && responseCode != HttpConnection.HTTP_CREATED) {
			throw new System.IO.IOException(MessageFormat.Format(LfsText.Get().serverFailure, contentServer.GetURL(), Integer.ValueOf(responseCode)));
		}
	}
}
