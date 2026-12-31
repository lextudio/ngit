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

/*
 * The <code>pre-push</code> hook implementation. The pre-push hook runs during
 * git push, after the remote refs have been updated but before any objects have
 * been transferred.
 *
 * @since 4.2
 */
public class PrePushHook : GitHook<string> {
	/*
	 * Constant indicating the name of the pre-push hook.
	 */
	public const string NAME = "pre-push";

	//$NON-NLS-1$
	private string remoteName;

	private string remoteLocation;

	private string refs;

	private bool dryRun;

	/*
	 * Constructor for PrePushHook
	 * <p>
	 * This constructor will use the default error stream.
	 * </p>
	 *
	 * @param repo
	 *            The repository
	 * @param outputStream
	 *            The output stream the hook must use. {@code null} is allowed,
	 *            in which case the hook will use {@code System.out}.
	 */
	protected internal PrePushHook(global::NGit.Repository repo, PrintStream outputStream) : base(repo, outputStream) {
	}

	/*
	 * Constructor for PrePushHook
	 *
	 * @param repo
	 *            The repository
	 * @param outputStream
	 *            The output stream the hook must use. {@code null} is allowed,
	 *            in which case the hook will use {@code System.out}.
	 * @param errorStream
	 *            The error stream the hook must use. {@code null} is allowed,
	 *            in which case the hook will use {@code System.err}.
	 * @since 5.6
	 */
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

	/*
	 * @return {@code true}
	 */
	private bool CanRun() {
		return true;
	}

	public override string HookName => NAME;

	/*
	 * {@inheritDoc}
	 * <p>
	 * This hook receives two parameters, which is the name and the location of
	 * the remote repository.
	 */
	protected internal override string[] Parameters {
		get {
			if (remoteName == null) {
				remoteName = remoteLocation;
			}
			return new string[] { remoteName, remoteLocation };
		}
	}

	/*
	 * Set remote name
	 *
	 * @param name
	 *            remote name
	 */
	public virtual void SetRemoteName(string name) {
		remoteName = name;
	}

	/*
	 * Get remote name
	 *
	 * @return remote name or null
	 * @since 4.11
	 */
	protected internal virtual string RemoteName => remoteName;

	/*
	 * Set remote location
	 *
	 * @param location
	 *            a remote location
	 */
	public virtual void SetRemoteLocation(string location) {
		remoteLocation = location;
	}

	/*
	 * Sets whether the push is a dry run.
	 *
	 * @param dryRun
	 *            {@code true} if the push is a dry run, {@code false} otherwise
	 * @since 6.2
	 */
	public virtual void SetDryRun(bool dryRun) {
		this.dryRun = dryRun;
	}

	/*
	 * Tells whether the push is a dry run.
	 *
	 * @return {@code true} if the push is a dry run, {@code false} otherwise
	 * @since 6.2
	 */
	protected internal virtual bool IsDryRun => dryRun;

	/*
	 * Set Refs
	 *
	 * @param toRefs
	 *            a collection of {@code RemoteRefUpdate}s
	 */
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
