/*
 * Copyright (C) 2010, Google Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Transport;

using Sharpen;
using JGitText = NGit.Internal.JGitText;

/// <summary>
/// A credential requested from a
/// <see cref="CredentialsProvider"/>.
///
/// Most users should work with the specialized subclasses:
/// </summary>
/// <remarks>
/// <list type="bullet">
/// <item><description><see cref="CredentialItem.Username"/> for
/// usernames</description></item>
/// <item><description><see cref="CredentialItem.Password"/> for
/// passwords</description></item>
/// <item><description><see cref="CredentialItem.StringType"/> for other
/// general string information</description></item>
/// <item><description><see cref="CredentialItem.CharArrayType"/> for other
/// general secret information</description></item>
/// </list>
///
/// This class is not thread-safe. Applications should construct their own
/// instance for each use, as the value is held within the CredentialItem object.
/// </remarks>
public abstract class CredentialItem {
	private readonly string promptText;

	private readonly bool valueSecure;

	/// <summary>Initialize a prompt.</summary>
	/// <param name="promptText">
	/// prompt to display to the user alongside of the input field.
	///            Should be sufficient text to indicate what to supply for this
	///            item.
	/// </param>
	/// <param name="maskValue">
	/// true if the value should be masked from displaying during
	///            input. This should be true for passwords and other secrets,
	///            false for names and other public data.
	/// </param>
	public CredentialItem(string promptText, bool maskValue) {
		this.promptText = promptText;
		this.valueSecure = maskValue;
	}

	/// <summary>Get prompt to display to the user.</summary>
	/// <value>prompt to display to the user.</value>
	public virtual string PromptText => promptText;

	/// <summary>Whether the value should be masked when entered.</summary>
	/// <value>true if the value should be masked when entered.</value>
	public virtual bool IsValueSecure => valueSecure;

	/// <summary>Clear the stored value, destroying it as much as possible.</summary>
	public abstract void Clear();

	/// <summary>
	/// An item whose value is stored as a string.
	///
	/// When working with secret data, consider <see cref="CredentialItem.CharArrayType"/> instead, as
	/// the internal members of the array can be cleared, reducing the chances
	/// that the password is left in memory after authentication is completed.
	/// </summary>
	public class StringType : CredentialItem {
		internal string value;

		/// <summary>Initialize a prompt for a single string.</summary>
		/// <param name="promptText">
		/// prompt to display to the user alongside of the input
		///            field. Should be sufficient text to indicate what to
		///            supply for this item.
		/// </param>
		/// <param name="maskValue">
		/// true if the value should be masked from displaying during
		///            input. This should be true for passwords and other
		///            secrets, false for names and other public data.
		/// </param>
		public StringType(string promptText, bool maskValue) : base(promptText, maskValue) {
		}

		public override void Clear() {
			value = null;
		}

		/// <summary>Get value</summary>
		/// <value>the current value</value>
		public virtual string Value => value;

		/// <summary>Set value</summary>
		/// <param name="newValue">the new value</param>
		public virtual void SetValue(string newValue) {
			value = newValue;
		}
	}

	/// <summary>An item whose value is stored as a char[] and is therefore clearable.</summary>
	public class CharArrayType : CredentialItem {
		internal char[] value;

		/// <summary>Initialize a prompt for a secure value stored in a character array.</summary>
		/// <param name="promptText">
		/// prompt to display to the user alongside of the input
		///            field. Should be sufficient text to indicate what to
		///            supply for this item.
		/// </param>
		/// <param name="maskValue">
		/// true if the value should be masked from displaying during
		///            input. This should be true for passwords and other
		///            secrets, false for names and other public data.
		/// </param>
		public CharArrayType(string promptText, bool maskValue) : base(promptText, maskValue) {
		}

		/// <summary>Destroys the current value, clearing the internal array.</summary>
		public override void Clear() {
			if (value != null) {
				Arrays.Fill(value, unchecked((char)(0)));
				value = null;
			}
		}

		/// <summary>
		/// Get the current value.
		///
		/// The returned array will be cleared out when <see cref="CredentialItem.CharArrayType.Clear"/> is
		/// called. Callers that need the array elements to survive should delay
		/// invoking <c>clear()</c> until the value is no longer necessary.
		/// </summary>
		/// <value>
		/// the current value array. The actual internal array is
		///         returned, reducing the number of copies present in memory.
		/// </value>
		public virtual char[] Value => value;

		/// <summary>Set the new value, clearing the old value array.</summary>
		/// <param name="newValue">if not null, the array is copied.</param>
		public virtual void SetValue(char[] newValue) {
			Clear();
			if (newValue != null) {
				value = new char[newValue.Length];
				JavaSystem.Arraycopy(newValue, 0, value, 0, newValue.Length);
			}
		}

		/// <summary>Set the new value, clearing the old value array.</summary>
		/// <param name="newValue">the new internal array. The array is NOT copied.</param>
		public virtual void SetValueNoCopy(char[] newValue) {
			Clear();
			value = newValue;
		}
	}

	/// <summary>An item whose value is a boolean choice, presented as Yes/No.</summary>
	public class YesNoType : CredentialItem {
		internal bool value;

		/// <summary>Initialize a prompt for a single boolean answer.</summary>
		/// <param name="promptText">
		/// prompt to display to the user alongside of the input
		///            field. Should be sufficient text to indicate what to
		///            supply for this item.
		/// </param>
		public YesNoType(string promptText) : base(promptText, false) {
		}

		public override void Clear() {
			value = false;
		}

		/// <summary>Get value</summary>
		/// <value>the current value</value>
		public virtual bool Value => value;

		/// <summary>Set the new value.</summary>
		/// <param name="newValue">the new value</param>
		public virtual void SetValue(bool newValue) {
			value = newValue;
		}
	}

	/// <summary>An advice message presented to the user, with no response required.</summary>
	public class InformationalMessage : CredentialItem {
		/// <summary>Initialize an informational message.</summary>
		/// <param name="messageText">message to display to the user.</param>
		public InformationalMessage(string messageText) : base(messageText, false) {
		}

		public override void Clear() {
			// Nothing to clear.
		}
	}

	/// <summary>Prompt for a username, which is not masked on input.</summary>
	public class Username : CredentialItem.StringType {
		/// <summary>Initialize a new username item, with a default username prompt.</summary>
		public Username() : base(JGitText.Get().credentialUsername, false) {
		}
	}

	/// <summary>Prompt for a password, which is masked on input.</summary>
	public class Password : CredentialItem.CharArrayType {
		/// <summary>Initialize a new password item, with a default password prompt.</summary>
		public Password() : base(JGitText.Get().credentialPassword, true) {
		}

		/// <summary>Initialize a new password item, with given prompt.</summary>
		/// <param name="msg">prompt message</param>
		public Password(string msg) : base(msg, true) {
		}
	}
}
