/*
 * Copyright (C) 2009, Google Inc.
 * Copyright (C) 2009, Yann Simon <yann.simon.fr@gmail.com>
 * Copyright (C) 2011, Matthias Sohn <matthias.sohn@sap.com> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit;

using Sharpen;
using SystemReader = NGit.Util.SystemReader;

/// <summary>The standard "user" configuration parameters.</summary>
public class UserConfig {
	/// <summary>Key for <see cref="Config.Get"/>.</summary>
	[Sharpen.JavaName("KEY")] public static readonly Config.ISectionParser<UserConfig> Key = new Config.SectionParserLambda<UserConfig>((a0_) => new UserConfig(a0_));

	private string authorName;

	private string authorEmail;

	private string committerName;

	private string committerEmail;

	private bool isAuthorNameImplicit;

	private bool isAuthorEmailImplicit;

	private bool isCommitterNameImplicit;

	private bool isCommitterEmailImplicit;

	private UserConfig(Config rc) {
		authorName = GetNameInternal(rc, Constants.GitAuthorNameKey);
		if (authorName == null) {
			authorName = GetDefaultUserName();
			isAuthorNameImplicit = true;
		}
		authorEmail = GetEmailInternal(rc, Constants.GitAuthorEmailKey);
		if (authorEmail == null) {
			authorEmail = GetDefaultEmail();
			isAuthorEmailImplicit = true;
		}
		committerName = GetNameInternal(rc, Constants.GitCommitterNameKey);
		if (committerName == null) {
			committerName = GetDefaultUserName();
			isCommitterNameImplicit = true;
		}
		committerEmail = GetEmailInternal(rc, Constants.GitCommitterEmailKey);
		if (committerEmail == null) {
			committerEmail = GetDefaultEmail();
			isCommitterEmailImplicit = true;
		}
	}

	/// <summary>Get the author name as defined in the git variables and configurations.</summary>
	/// <value>
	/// the author name as defined in the git variables and
	///         configurations. If no name could be found, try to use the system
	///         user name instead.
	/// </value>
	public virtual string AuthorName => authorName;

	/// <summary>
	/// Get the committer name as defined in the git variables and
	/// configurations.
	/// </summary>
	/// <value>
	/// the committer name as defined in the git variables and
	///         configurations. If no name could be found, try to use the system
	///         user name instead.
	/// </value>
	public virtual string CommitterName => committerName;

	/// <summary>Get the author email as defined in git variables and configurations.</summary>
	/// <value>
	/// the author email as defined in git variables and configurations.
	///         If no email could be found, try to propose one default with the
	///         user name and the host name.
	/// </value>
	public virtual string AuthorEmail => authorEmail;

	/// <summary>Get the committer email as defined in git variables and configurations.</summary>
	/// <value>
	/// the committer email as defined in git variables and
	///         configurations. If no email could be found, try to propose one
	///         default with the user name and the host name.
	/// </value>
	public virtual string CommitterEmail => committerEmail;

	/// <summary>
	/// Whether the author name was not explicitly configured but constructed
	/// from information the system has about the logged on user
	/// </summary>
	/// <value>
	/// true if the author name was not explicitly configured but
	///         constructed from information the system has about the logged on
	///         user
	/// </value>
	public virtual bool IsAuthorNameImplicit => isAuthorNameImplicit;

	/// <summary>
	/// Whether the author email was not explicitly configured but constructed
	/// from information the system has about the logged on user
	/// </summary>
	/// <value>
	/// true if the author email was not explicitly configured but
	///         constructed from information the system has about the logged on
	///         user
	/// </value>
	public virtual bool IsAuthorEmailImplicit => isAuthorEmailImplicit;

	/// <summary>
	/// Whether the committer name was not explicitly configured but constructed
	/// from information the system has about the logged on user
	/// </summary>
	/// <value>
	/// true if the committer name was not explicitly configured but
	///         constructed from information the system has about the logged on
	///         user
	/// </value>
	public virtual bool IsCommitterNameImplicit => isCommitterNameImplicit;

	/// <summary>
	/// Whether the author email was not explicitly configured but constructed
	/// from information the system has about the logged on user
	/// </summary>
	/// <value>
	/// true if the author email was not explicitly configured but
	///         constructed from information the system has about the logged on
	///         user
	/// </value>
	public virtual bool IsCommitterEmailImplicit => isCommitterEmailImplicit;

	private static string GetNameInternal(Config rc, string envKey) {
		// try to get the user name for the system property GIT_XXX_NAME
		string username = System().Getenv(envKey);
		if (username == null) {
			// try to get the user name from the local and global
			// configurations.
			username = rc.GetString("user", null, "name");
			//$NON-NLS-1$ //$NON-NLS-2$
		}
		return StripInvalidCharacters(username);
	}

	/// <returns>
	/// try to get user name of the logged on user from the operating
	///         system
	/// </returns>
	private static string GetDefaultUserName() {
		// get the system user name
		string username = System().GetProperty(Constants.OsUserNameKey);
		if (username == null) {
			username = Constants.UnknownUserDefault;
		}
		return username;
	}

	private static string GetEmailInternal(Config rc, string envKey) {
		// try to get the email for the system property GIT_XXX_EMAIL
		string email = System().Getenv(envKey);
		if (email == null) {
			// try to get the email from the local and global configurations.
			email = rc.GetString("user", null, "email");
			//$NON-NLS-1$ //$NON-NLS-2$
		}
		return StripInvalidCharacters(email);
	}

	private static string StripInvalidCharacters(string s) {
		return s == null ? null : s.ReplaceAll("<|>|\n", "");
		//$NON-NLS-1$//$NON-NLS-2$
	}

	/// <returns>
	/// try to construct email for logged on user using system
	///         information
	/// </returns>
	private static string GetDefaultEmail() {
		// try to construct an email
		string username = GetDefaultUserName();
		return username + "@" + System().Hostname;
		//$NON-NLS-1$
	}

	private static SystemReader System() {
		return SystemReader.GetInstance();
	}
}
