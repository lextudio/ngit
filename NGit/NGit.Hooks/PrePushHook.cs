/*
 * Copyright (C) 2015, 2022 Obeo and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Hooks;

using Sharpen;
using ObjectId = NGit.ObjectId;
using RemoteRefUpdate = NGit.Transport.RemoteRefUpdate;

/// <summary>
/// The <c>pre-push</c> hook implementation. The pre-push hook runs during
/// git push, after the remote refs have been updated but before any objects have
/// been transferred.
/// </summary>
public class PrePushHook : GitHook<string> {
	/// <summary>Constant indicating the name of the pre-push hook.</summary>
	[Sharpen.JavaName("NAME")] public const string Name = "pre-push";

	//$NON-NLS-1$
	private string remoteName;

	private string remoteLocation;

	private string refs;

	private bool dryRun;

	/// <summary>Constructor for PrePushHook</summary>
	/// <param name="repo">The repository</param>
	/// <param name="outputStream">
	/// The output stream the hook must use. <c>null</c> is allowed,
	///            in which case the hook will use <c>System.out</c>.
	/// </param>
	/// <remarks>This constructor will use the default error stream.</remarks>
	protected internal PrePushHook(global::NGit.Repository repo, PrintStream outputStream) : base(repo, outputStream) {
	}

	/// <summary>Constructor for PrePushHook</summary>
	/// <param name="repo">The repository</param>
	/// <param name="outputStream">
	/// The output stream the hook must use. <c>null</c> is allowed,
	///            in which case the hook will use <c>System.out</c>.
	/// </param>
	/// <param name="errorStream">
	/// The error stream the hook must use. <c>null</c> is allowed,
	///            in which case the hook will use <c>System.err</c>.
	/// </param>
	protected internal PrePushHook(global::NGit.Repository repo, PrintStream outputStream, PrintStream errorStream) : base(repo, outputStream, errorStream) {
	}

	protected internal override string StdinArgs => refs;

	public override string Call() {
		if (CanRun()) {
			DoRun();
		}
		return "";
		//$NON-NLS-1$
	}

	/// <returns><c>true</c></returns>
	private bool CanRun() {
		return true;
	}

	public override string HookName => Name;

	/// <summary>
	/// This hook receives two parameters, which is the name and the location of
	/// the remote repository.
	/// </summary>
	protected internal override string[] Parameters {
		get {
			if (remoteName == null) {
				remoteName = remoteLocation;
			}
			return new string[] { remoteName, remoteLocation };
		}
	}

	/// <summary>Set remote name</summary>
	/// <param name="name">remote name</param>
	public virtual void SetRemoteName(string name) {
		remoteName = name;
	}

	/// <summary>Get remote name</summary>
	/// <value>remote name or null</value>
	protected internal virtual string RemoteName => remoteName;

	/// <summary>Set remote location</summary>
	/// <param name="location">a remote location</param>
	public virtual void SetRemoteLocation(string location) {
		remoteLocation = location;
	}

	/// <summary>Sets whether the push is a dry run.</summary>
	/// <param name="dryRun"><c>true</c> if the push is a dry run, <c>false</c> otherwise</param>
	public virtual void SetDryRun(bool dryRun) {
		this.dryRun = dryRun;
	}

	/// <summary>Tells whether the push is a dry run.</summary>
	/// <value><c>true</c> if the push is a dry run, <c>false</c> otherwise</value>
	protected internal virtual bool IsDryRun => dryRun;

	/// <summary>Set Refs</summary>
	/// <param name="toRefs">a collection of <c>RemoteRefUpdate</c>s</param>
	public virtual void SetRefs(Collection<RemoteRefUpdate> toRefs) {
		StringBuilder b = new StringBuilder();
		foreach (RemoteRefUpdate u in toRefs) {
			b.Append(u.SrcRef);
			b.Append(" ");
			//$NON-NLS-1$
			b.Append(u.NewObjectId.GetName());
			b.Append(" ");
			//$NON-NLS-1$
			b.Append(u.RemoteName);
			b.Append(" ");
			//$NON-NLS-1$
			ObjectId ooid = u.ExpectedOldObjectId;
			b.Append((ooid == null) ? ObjectId.ZeroId().GetName() : ooid.GetName());
			b.Append("\n");
			//$NON-NLS-1$
		}
		refs = b.ToString();
	}
}
