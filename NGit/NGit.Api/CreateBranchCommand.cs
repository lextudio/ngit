/*
 * Copyright (C) 2010, Mathias Kinzler <mathias.kinzler@sap.com>
 * Copyright (C) 2010, Chris Aniszczyk <caniszczyk@gmail.com> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Api;

using Sharpen;
using ConfigConstants = NGit.ConfigConstants;
using Constants = NGit.Constants;
using IRef = NGit.IRef;
using InvalidRefNameException = NGit.Api.Errors.InvalidRefNameException;
using JGitInternalException = NGit.Api.Errors.JGitInternalException;
using JGitText = NGit.Internal.JGitText;
using ObjectId = NGit.ObjectId;
using RefAlreadyExistsException = NGit.Api.Errors.RefAlreadyExistsException;
using RefNotFoundException = NGit.Api.Errors.RefNotFoundException;
using RefUpdate = NGit.RefUpdate;
using RevCommit = NGit.Revwalk.RevCommit;
using RevWalk = NGit.Revwalk.RevWalk;
using StoredConfig = NGit.StoredConfig;

/// <summary>Used to create a local branch.</summary>
/// <seealso href="http://www.kernel.org/pub/software/scm/git/docs/git-branch.html"/>
public class CreateBranchCommand : GitCommand<IRef> {
	private string name;

	private bool force = false;

	private CreateBranchCommand.SetupUpstreamMode upstreamMode;

	private string startPoint = Constants.Head;

	private RevCommit startCommit;

	/// <summary>
	/// The modes available for setting up the upstream configuration
	/// (corresponding to the --set-upstream, --track, --no-track options
	/// </summary>
	public class SetupUpstreamMode : Sharpen.Enum {
		/// <summary>Corresponds to the --track option</summary>
		[Sharpen.JavaName("TRACK")] public static readonly SetupUpstreamMode Track = (SetupUpstreamMode)new SetupUpstreamMode().Init("TRACK", 0);

		/// <summary>Corresponds to the --no-track option</summary>
		[Sharpen.JavaName("NOTRACK")] public static readonly SetupUpstreamMode Notrack = (SetupUpstreamMode)new SetupUpstreamMode().Init("NOTRACK", 1);

		/// <summary>Corresponds to the --set-upstream option</summary>
		[Sharpen.JavaName("SET_UPSTREAM")] public static readonly SetupUpstreamMode SetUpstream = (SetupUpstreamMode)new SetupUpstreamMode().Init("SET_UPSTREAM", 2);

		private static readonly SetupUpstreamMode[] values_ = { Track, Notrack, SetUpstream };

		public static SetupUpstreamMode[] Values() {
			return (SetupUpstreamMode[])values_.Clone();
		}

		public static SetupUpstreamMode ValueOf(string name) {
			return (SetupUpstreamMode)Sharpen.Enum.ValueOf(typeof(SetupUpstreamMode), name);
		}
	}

	/// <summary>Constructor for CreateBranchCommand</summary>
	/// <param name="repo">the <see cref="global::NGit.Repository"/></param>
	protected internal CreateBranchCommand(global::NGit.Repository repo) : base(repo) {
	}

	public override IRef Call() {
		CheckCallable();
		ProcessOptions();
		try {
			using (RevWalk revWalk = new RevWalk(repo))
			{
				bool exists = repo.FindRef(Constants.RHeads + name) != null;
				if (!force && exists) {
					throw new RefAlreadyExistsException(MessageFormat.Format(JGitText.Get().refAlreadyExists1, name));
				}
				ObjectId startAt = GetStartPointObjectId();
				string startPointFullName = null;
				if (startPoint != null) {
					IRef baseRef = repo.FindRef(startPoint);
					if (baseRef != null) {
						startPointFullName = baseRef.Name;
					}
				}
				// determine whether we are based on a commit,
				// a branch, or a tag and compose the reflog message
				string refLogMessage;
				string baseBranch = "";
				//$NON-NLS-1$
				if (startPointFullName == null) {
					string baseCommit;
					if (startCommit != null) {
						baseCommit = startCommit.ShortMessage;
					}
					else {
						RevCommit commit = revWalk.ParseCommit(repo.Resolve(StartPointOrHead));
						baseCommit = commit.ShortMessage;
					}
					if (exists) {
						refLogMessage = "branch: Reset start-point to commit " + baseCommit;
					}
					else {
						refLogMessage = "branch: Created from commit " + baseCommit;
					}
					//$NON-NLS-1$
				}
				else if (startPointFullName.StartsWithOrdinal(Constants.RHeads) || startPointFullName.StartsWithOrdinal(Constants.RRemotes)) {
					baseBranch = startPointFullName;
					if (exists) {
						refLogMessage = "branch: Reset start-point to branch " + startPointFullName;
					}
					else {
						refLogMessage = "branch: Created from branch " + baseBranch;
					}
					//$NON-NLS-1$
				}
				else {
					startAt = revWalk.Peel(revWalk.ParseAny(startAt));
					if (exists) {
						refLogMessage = "branch: Reset start-point to tag " + startPointFullName;
					}
					else {
						refLogMessage = "branch: Created from tag " + startPointFullName;
					}
				}
				RefUpdate updateRef = repo.UpdateRef(Constants.RHeads + name);
				updateRef.SetNewObjectId(startAt);
				updateRef.SetRefLogMessage(refLogMessage, false);
				RefUpdate.Result updateResult;
				if (exists && force) {
					updateResult = updateRef.ForceUpdate();
				}
				else {
					updateResult = updateRef.Update();
				}
				SetCallable(false);
				bool ok = false;
				switch (updateResult.Ordinal()) {
				case 3 /* NEW */:
					ok = !exists;
					break;
				case 2 /* NO_CHANGE */:
				case 5 /* FAST_FORWARD */:
				case 4 /* FORCED */:
					ok = exists;
					break;
				default:
					break;
				}
				if (!ok) {
					throw new JGitInternalException(MessageFormat.Format(JGitText.Get().createBranchUnexpectedResult, updateResult.Name()));
				}
				IRef result = repo.FindRef(name);
				if (result == null) {
					throw new JGitInternalException(JGitText.Get().createBranchFailedUnknownReason);
				}
				if (baseBranch.Length == 0) {
					return result;
				}
				// if we are based on another branch, see
				// if we need to configure upstream configuration: first check
				// whether the setting was done explicitly
				bool doConfigure;
				if (upstreamMode == CreateBranchCommand.SetupUpstreamMode.SetUpstream || upstreamMode == CreateBranchCommand.SetupUpstreamMode.Track) {
					doConfigure = true;
				}
				else if (upstreamMode == CreateBranchCommand.SetupUpstreamMode.Notrack) {
					doConfigure = false;
				}
				else {
					// if there was no explicit setting, check the configuration
					string autosetupflag = repo.GetConfig().GetString(ConfigConstants.ConfigBranchSection, null, ConfigConstants.ConfigKeyAutosetupmerge);
					if ("false".Equals(autosetupflag)) {
						//$NON-NLS-1$
						doConfigure = false;
					}
					else if ("always".Equals(autosetupflag)) {
						//$NON-NLS-1$
						doConfigure = true;
					}
					else {
						// in this case, the default is to configure
						// only in case the base branch was a remote branch
						doConfigure = baseBranch.StartsWithOrdinal(Constants.RRemotes);
					}
				}
				if (doConfigure) {
					StoredConfig config = repo.GetConfig();
					string remoteName = repo.GetRemoteName(baseBranch);
					if (remoteName != null) {
						string branchName = repo.ShortenRemoteBranchName(baseBranch);
						config.SetString(ConfigConstants.ConfigBranchSection, name, ConfigConstants.ConfigKeyRemote, remoteName);
						config.SetString(ConfigConstants.ConfigBranchSection, name, ConfigConstants.ConfigKeyMerge, Constants.RHeads + branchName);
					}
					else {
						// set "." as remote
						config.SetString(ConfigConstants.ConfigBranchSection, name, ConfigConstants.ConfigKeyRemote, ".");
						//$NON-NLS-1$
						config.SetString(ConfigConstants.ConfigBranchSection, name, ConfigConstants.ConfigKeyMerge, baseBranch);
					}
					config.Save();
				}
				return result;
			}
		}
		catch (System.IO.IOException ioe) {
			throw new JGitInternalException(ioe.Message, ioe);
		}
	}

	private ObjectId GetStartPointObjectId() {
		if (startCommit != null) {
			return startCommit.Id;
		}
		string startPointOrHead = StartPointOrHead;
		ObjectId result = repo.Resolve(startPointOrHead);
		if (result == null) {
			throw new RefNotFoundException(MessageFormat.Format(JGitText.Get().refNotResolved, startPointOrHead));
		}
		return result;
	}

	private string StartPointOrHead => startPoint != null ? startPoint : Constants.Head;

	private void ProcessOptions() {
		if (name == null || !global::NGit.Repository.IsValidRefName(Constants.RHeads + name) || !IsValidBranchName(name)) {
			throw new InvalidRefNameException(MessageFormat.Format(JGitText.Get().branchNameInvalid, name == null ? "<null>" : name));
		}
		//$NON-NLS-1$
	}

	/// <summary>Check if the given branch name is valid</summary>
	/// <param name="branchName">branch name to check</param>
	/// <returns><c>true</c> if the branch name is valid</returns>
	public static bool IsValidBranchName(string branchName) {
		if (Constants.Head.Equals(branchName)) {
			return false;
		}
		return !branchName.StartsWithOrdinal("-");
		//$NON-NLS-1$
	}

	/// <summary>Set the name of the new branch</summary>
	/// <param name="name">the name of the new branch</param>
	/// <returns>this instance</returns>
	public virtual CreateBranchCommand SetName(string name) {
		CheckCallable();
		this.name = name;
		return this;
	}

	/// <summary>Set whether to create the branch forcefully</summary>
	/// <param name="force">
	/// if <c>true</c> and the branch with the given name
	///            already exists, the start-point of an existing branch will be
	///            set to a new start-point; if false, the existing branch will
	///            not be changed
	/// </param>
	/// <returns>this instance</returns>
	public virtual CreateBranchCommand SetForce(bool force) {
		CheckCallable();
		this.force = force;
		return this;
	}

	/// <summary>Set the start point</summary>
	/// <param name="startPoint">
	/// corresponds to the start-point option; if <c>null</c>,
	///            the current HEAD will be used
	/// </param>
	/// <returns>this instance</returns>
	public virtual CreateBranchCommand SetStartPoint(string startPoint) {
		CheckCallable();
		this.startPoint = startPoint;
		this.startCommit = null;
		return this;
	}

	/// <summary>Set the start point</summary>
	/// <param name="startPoint">
	/// corresponds to the start-point option; if <c>null</c>,
	///            the current HEAD will be used
	/// </param>
	/// <returns>this instance</returns>
	public virtual CreateBranchCommand SetStartPoint(RevCommit startPoint) {
		CheckCallable();
		this.startCommit = startPoint;
		this.startPoint = null;
		return this;
	}

	/// <summary>Set the upstream mode</summary>
	/// <param name="mode">
	/// corresponds to the --track/--no-track/--set-upstream options;
	///            may be <c>null</c>
	/// </param>
	/// <returns>this instance</returns>
	public virtual CreateBranchCommand SetUpstreamMode(CreateBranchCommand.SetupUpstreamMode mode) {
		CheckCallable();
		this.upstreamMode = mode;
		return this;
	}
}
