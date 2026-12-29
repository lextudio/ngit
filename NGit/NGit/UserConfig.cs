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

/*
 * The standard "user" configuration parameters.
 */
public class UserConfig {
	/* Key for {@link Config#get(SectionParser)}. */
	public static readonly Config.SectionParser<UserConfig> KEY = new Config.SectionParserLambda<UserConfig>((a0_) => new UserConfig(a0_));

	private string authorName;

	private string authorEmail;

	private string committerName;

	private string committerEmail;

	private bool isAuthorNameImplicit;

	private bool isAuthorEmailImplicit;

	private bool isCommitterNameImplicit;

	private bool isCommitterEmailImplicit;

	private UserConfig(Config rc) {
		authorName = GetNameInternal(rc, Constants.GIT_AUTHOR_NAME_KEY);
		if (authorName == null) {
			authorName = GetDefaultUserName();
			isAuthorNameImplicit = true;
		}
		authorEmail = GetEmailInternal(rc, Constants.GIT_AUTHOR_EMAIL_KEY);
		if (authorEmail == null) {
			authorEmail = GetDefaultEmail();
			isAuthorEmailImplicit = true;
		}
		committerName = GetNameInternal(rc, Constants.GIT_COMMITTER_NAME_KEY);
		if (committerName == null) {
			committerName = GetDefaultUserName();
			isCommitterNameImplicit = true;
		}
		committerEmail = GetEmailInternal(rc, Constants.GIT_COMMITTER_EMAIL_KEY);
		if (committerEmail == null) {
			committerEmail = GetDefaultEmail();
			isCommitterEmailImplicit = true;
		}
	}

	/*
	 * Get the author name as defined in the git variables and configurations.
	 *
	 * @return the author name as defined in the git variables and
	 *         configurations. If no name could be found, try to use the system
	 *         user name instead.
	 */
	public virtual string GetAuthorName() {
		return authorName;
	}

	/*
	 * Get the committer name as defined in the git variables and
	 * configurations.
	 *
	 * @return the committer name as defined in the git variables and
	 *         configurations. If no name could be found, try to use the system
	 *         user name instead.
	 */
	public virtual string GetCommitterName() {
		return committerName;
	}

	/*
	 * Get the author email as defined in git variables and configurations.
	 *
	 * @return the author email as defined in git variables and configurations.
	 *         If no email could be found, try to propose one default with the
	 *         user name and the host name.
	 */
	public virtual string GetAuthorEmail() {
		return authorEmail;
	}

	/*
	 * Get the committer email as defined in git variables and configurations.
	 *
	 * @return the committer email as defined in git variables and
	 *         configurations. If no email could be found, try to propose one
	 *         default with the user name and the host name.
	 */
	public virtual string GetCommitterEmail() {
		return committerEmail;
	}

	/*
	 * Whether the author name was not explicitly configured but constructed
	 * from information the system has about the logged on user
	 *
	 * @return true if the author name was not explicitly configured but
	 *         constructed from information the system has about the logged on
	 *         user
	 */
	public virtual bool IsAuthorNameImplicit() {
		return isAuthorNameImplicit;
	}

	/*
	 * Whether the author email was not explicitly configured but constructed
	 * from information the system has about the logged on user
	 *
	 * @return true if the author email was not explicitly configured but
	 *         constructed from information the system has about the logged on
	 *         user
	 */
	public virtual bool IsAuthorEmailImplicit() {
		return isAuthorEmailImplicit;
	}

	/*
	 * Whether the committer name was not explicitly configured but constructed
	 * from information the system has about the logged on user
	 *
	 * @return true if the committer name was not explicitly configured but
	 *         constructed from information the system has about the logged on
	 *         user
	 */
	public virtual bool IsCommitterNameImplicit() {
		return isCommitterNameImplicit;
	}

	/*
	 * Whether the author email was not explicitly configured but constructed
	 * from information the system has about the logged on user
	 *
	 * @return true if the author email was not explicitly configured but
	 *         constructed from information the system has about the logged on
	 *         user
	 */
	public virtual bool IsCommitterEmailImplicit() {
		return isCommitterEmailImplicit;
	}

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

	/*
	 * @return try to get user name of the logged on user from the operating
	 *         system
	 */
	private static string GetDefaultUserName() {
		// get the system user name
		string username = System().GetProperty(Constants.OS_USER_NAME_KEY);
		if (username == null) {
			username = Constants.UNKNOWN_USER_DEFAULT;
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

	/*
	 * @return try to construct email for logged on user using system
	 *         information
	 */
	private static string GetDefaultEmail() {
		// try to construct an email
		string username = GetDefaultUserName();
		return username + "@" + System().GetHostname();
		//$NON-NLS-1$
	}

	private static SystemReader System() {
		return SystemReader.GetInstance();
	}
}
