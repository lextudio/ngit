/*
 * Copyright (C) 2016, 2021 Christian Halstrick <christian.halstrick@sap.com> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Lfs;

using Sharpen;
using AnyLongObjectId = NGit.Lfs.Lib.AnyLongObjectId;
using Constants = NGit.Constants;
using FilterCommand = NGit.Attributes.FilterCommand;
using FilterCommandFactoryLambda = NGit.Attributes.FilterCommandFactoryLambda;
using FilterCommandRegistry = NGit.Attributes.FilterCommandRegistry;
using HttpSupport = NGit.Util.HttpSupport;
using IFilterCommandFactory = NGit.Attributes.IFilterCommandFactory;
using IHttpConnection = NGit.Transport.Http.IHttpConnection;
using LfsConnectionFactory = NGit.Lfs.Internal.LfsConnectionFactory;
using LfsText = NGit.Lfs.Internal.LfsText;
using Repository = NGit.Repository;

/// <summary>
/// Built-in LFS smudge filter
///
/// When content is read from git's object-database and written to the filesystem
/// and this filter is configured for that content, then this filter will replace
/// the content of LFS pointer files with the original content. This happens e.g.
/// when a checkout needs to update a working tree file which is under LFS
/// control.
/// </summary>
public class SmudgeFilter : FilterCommand {
	/// <summary>Max number of bytes to copy in a single <see cref="SmudgeFilter.Run"/> call.</summary>
	[Sharpen.JavaName("MAX_COPY_BYTES")] private const int MaxCopyBytes = 1024 * 1024 * 256;

	/// <summary>
	/// The factory is responsible for creating instances of
	/// <see cref="SmudgeFilter"/>
	/// </summary>
	[Sharpen.JavaName("FACTORY")] public static readonly IFilterCommandFactory Factory = new FilterCommandFactoryLambda((a0_, a1_, a2_) => new SmudgeFilter(a0_, a1_, a2_));

	/// <summary>Register this filter in JGit</summary>
	internal static void Register() {
		FilterCommandRegistry.Register(Constants.BuiltinFilterPrefix + global::NGit.Lfs.Lib.Constants.AttrFilterDriverPrefix + Constants.AttrFilterTypeSmudge, Factory);
	}

	/// <summary>Constructor for SmudgeFilter.</summary>
	/// <param name="db">a <see cref="Repository"/> object.</param>
	/// <param name="in">
	/// a <c>java.io.InputStream</c> object. The stream is closed in
	///            any case.
	/// </param>
	/// <param name="out">a <c>java.io.OutputStream</c> object.</param>
	/// <exception cref="System.IO.IOException">in case of an error</exception>
	public SmudgeFilter(Repository db, InputStream @in, OutputStream @out) : this(@in.MarkSupported() ? @in : new BufferedInputStream(@in), @out, db) {
	}

	private SmudgeFilter(InputStream @in, OutputStream @out, Repository db) : base(@in, @out) {
		InputStream from = @in;
		try {
			LfsPointer res = LfsPointer.ParseLfsPointer(from);
			if (res != null) {
				AnyLongObjectId oid = res.Oid;
				Lfs lfs = new Lfs(db);
				Path mediaFile = lfs.GetMediaFile(oid);
				if (!Files.Exists(mediaFile)) {
					DownloadLfsResource(lfs, db, res);
				}
				this.@in = Files.NewInputStream(mediaFile);
			}
			else {
				// Not swapped; stream was reset, don't close!
				from = null;
			}
		}
		finally {
			if (from != null) {
				from.Close();
				// Close the swapped-out stream
			}
		}
	}

	/// <summary>Download content which is hosted on a LFS server</summary>
	/// <param name="lfs">local <see cref="Lfs"/> storage.</param>
	/// <param name="db">the repository to work with</param>
	/// <param name="res">the objects to download</param>
	/// <returns>the paths of all mediafiles which have been downloaded</returns>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	public static Collection<Path> DownloadLfsResource(Lfs lfs, Repository db, params LfsPointer[] res) {
		Collection<Path> downloadedPaths = new ArrayList<Path>();
		Map<string, LfsPointer> oidStr2ptr = new HashMap<string, LfsPointer>();
		foreach (LfsPointer p in res) {
			oidStr2ptr.Put(p.Oid.Name(), p);
		}
		IHttpConnection lfsServerConn = LfsConnectionFactory.GetLfsConnection(db, HttpSupport.MethodPost, IProtocol.OperationDownload);
		Gson gson = IProtocol.Gson();
		lfsServerConn.OutputStream.Write(gson.ToJson(LfsConnectionFactory.ToRequest(IProtocol.OperationDownload, res)).GetBytes(StandardCharsets.UTF_8));
		int responseCode = lfsServerConn.ResponseCode;
		if (!(responseCode == IHttpConnection.HttpOk || responseCode == IHttpConnection.HttpNotAuthoritative)) {
			throw new System.IO.IOException(MessageFormat.Format(LfsText.Get().serverFailure, lfsServerConn.URL, Integer.ValueOf(responseCode)));
		}
		using (JsonReader reader = new JsonReader(new InputStreamReader(lfsServerConn.InputStream, StandardCharsets.UTF_8)))
		{
			IProtocol.Response resp = gson.FromJson<IProtocol.Response>(reader, typeof(IProtocol.Response));
			foreach (IProtocol.ObjectInfo o in resp.objects) {
				if (o.error != null) {
					throw new System.IO.IOException(MessageFormat.Format(LfsText.Get().protocolError, Integer.ValueOf(o.error.code), o.error.message));
				}
				if (o.actions == null) {
					continue;
				}
				LfsPointer ptr = oidStr2ptr.Get(o.oid);
				if (ptr == null) {
					// received an object we didn't request
					continue;
				}
				if (ptr.Size != o.size) {
					throw new System.IO.IOException(MessageFormat.Format(LfsText.Get().inconsistentContentLength, lfsServerConn.URL, Long.ValueOf(ptr.Size), Long.ValueOf(o.size)));
				}
				IProtocol.Action downloadAction = o.actions.Get(IProtocol.OperationDownload);
				if (downloadAction == null || downloadAction.href == null) {
					continue;
				}
				IHttpConnection contentServerConn = LfsConnectionFactory.GetLfsContentConnection(db, downloadAction, HttpSupport.MethodGet);
				responseCode = contentServerConn.ResponseCode;
				if (responseCode != IHttpConnection.HttpOk) {
					throw new System.IO.IOException(MessageFormat.Format(LfsText.Get().serverFailure, contentServerConn.URL, Integer.ValueOf(responseCode)));
				}
				Path path = lfs.GetMediaFile(ptr.Oid);
				Path parent = path.GetParent();
				if (parent != null) {
					parent.ToFile().Mkdirs();
				}
				using (InputStream contentIn = contentServerConn.InputStream)
				{
					long bytesCopied = Files.Copy(contentIn, path);
					if (bytesCopied != o.size) {
						throw new System.IO.IOException(MessageFormat.Format(LfsText.Get().wrongAmountOfDataReceived, contentServerConn.URL, Long.ValueOf(bytesCopied), Long.ValueOf(o.size)));
					}
					downloadedPaths.Add(path);
				}
			}
		}
		return downloadedPaths;
	}

	public override int Run() {
		try {
			int totalRead = 0;
			int length = 0;
			if (@in != null) {
				byte[] buf = new byte[8192];
				while ((length = @in.Read(buf)) != -1) {
					@out.Write(buf, 0, length);
					totalRead += length;
					// when threshold reached, loop back to the caller.
					// otherwise we could only support files up to 2GB (int
					// return type) properly. we will be called again as long as
					// we don't return -1 here.
					if (totalRead >= MaxCopyBytes) {
						// leave streams open - we need them in the next call.
						return totalRead;
					}
				}
			}
			if (totalRead == 0 && length == -1) {
				// we're totally done :) cleanup all streams
				@in.Close();
				@out.Close();
				return length;
			}
			return totalRead;
		}
		catch (System.IO.IOException e) {
			@in.Close();
			// clean up - we swapped this stream.
			@out.Close();
			throw e;
		}
	}
}
