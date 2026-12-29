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

/*
 * A credential requested from a
 * {@link org.eclipse.jgit.transport.CredentialsProvider}.
 *
 * Most users should work with the specialized subclasses:
 * <ul>
 * <li>{@link org.eclipse.jgit.transport.CredentialItem.Username} for
 * usernames</li>
 * <li>{@link org.eclipse.jgit.transport.CredentialItem.Password} for
 * passwords</li>
 * <li>{@link org.eclipse.jgit.transport.CredentialItem.StringType} for other
 * general string information</li>
 * <li>{@link org.eclipse.jgit.transport.CredentialItem.CharArrayType} for other
 * general secret information</li>
 * </ul>
 *
 * This class is not thread-safe. Applications should construct their own
 * instance for each use, as the value is held within the CredentialItem object.
 */
public abstract class CredentialItem {
	private readonly string promptText;

	private readonly bool valueSecure;

	/*
	 * Initialize a prompt.
	 *
	 * @param promptText
	 *            prompt to display to the user alongside of the input field.
	 *            Should be sufficient text to indicate what to supply for this
	 *            item.
	 * @param maskValue
	 *            true if the value should be masked from displaying during
	 *            input. This should be true for passwords and other secrets,
	 *            false for names and other public data.
	 */
	public CredentialItem(string promptText, bool maskValue) {
		this.promptText = promptText;
		this.valueSecure = maskValue;
	}

	/*
	 * Get prompt to display to the user.
	 *
	 * @return prompt to display to the user.
	 */
	public virtual string GetPromptText() {
		return promptText;
	}

	/*
	 * Whether the value should be masked when entered.
	 *
	 * @return true if the value should be masked when entered.
	 */
	public virtual bool IsValueSecure() {
		return valueSecure;
	}

	/*
	 * Clear the stored value, destroying it as much as possible.
	 */
	public abstract void Clear();

	/*
	 * An item whose value is stored as a string.
	 *
	 * When working with secret data, consider {@link CharArrayType} instead, as
	 * the internal members of the array can be cleared, reducing the chances
	 * that the password is left in memory after authentication is completed.
	 */
	public class StringType : CredentialItem {
		internal string value;

		/*
		 * Initialize a prompt for a single string.
		 *
		 * @param promptText
		 *            prompt to display to the user alongside of the input
		 *            field. Should be sufficient text to indicate what to
		 *            supply for this item.
		 * @param maskValue
		 *            true if the value should be masked from displaying during
		 *            input. This should be true for passwords and other
		 *            secrets, false for names and other public data.
		 */
		public StringType(string promptText, bool maskValue) : base(promptText, maskValue) {
		}

		public override void Clear() {
			value = null;
		}

		/*
		 * Get value
		 *
		 * @return the current value
		 */
		public virtual string GetValue() {
			return value;
		}

		/*
		 * Set value
		 *
		 * @param newValue
		 *            the new value
		 */
		public virtual void SetValue(string newValue) {
			value = newValue;
		}
	}

	/* An item whose value is stored as a char[] and is therefore clearable. */
	public class CharArrayType : CredentialItem {
		internal char[] value;

		/*
		 * Initialize a prompt for a secure value stored in a character array.
		 *
		 * @param promptText
		 *            prompt to display to the user alongside of the input
		 *            field. Should be sufficient text to indicate what to
		 *            supply for this item.
		 * @param maskValue
		 *            true if the value should be masked from displaying during
		 *            input. This should be true for passwords and other
		 *            secrets, false for names and other public data.
		 */
		public CharArrayType(string promptText, bool maskValue) : base(promptText, maskValue) {
		}

		/* Destroys the current value, clearing the internal array. */
		public override void Clear() {
			if (value != null) {
				Arrays.Fill(value, unchecked((char)(0)));
				value = null;
			}
		}

		/*
		 * Get the current value.
		 *
		 * The returned array will be cleared out when {@link #clear()} is
		 * called. Callers that need the array elements to survive should delay
		 * invoking {@code clear()} until the value is no longer necessary.
		 *
		 * @return the current value array. The actual internal array is
		 *         returned, reducing the number of copies present in memory.
		 */
		public virtual char[] GetValue() {
			return value;
		}

		/*
		 * Set the new value, clearing the old value array.
		 *
		 * @param newValue
		 *            if not null, the array is copied.
		 */
		public virtual void SetValue(char[] newValue) {
			Clear();
			if (newValue != null) {
				value = new char[newValue.Length];
				JavaSystem.Arraycopy(newValue, 0, value, 0, newValue.Length);
			}
		}

		/*
		 * Set the new value, clearing the old value array.
		 *
		 * @param newValue
		 *            the new internal array. The array is <b>NOT</b> copied.
		 */
		public virtual void SetValueNoCopy(char[] newValue) {
			Clear();
			value = newValue;
		}
	}

	/* An item whose value is a boolean choice, presented as Yes/No. */
	public class YesNoType : CredentialItem {
		internal bool value;

		/*
		 * Initialize a prompt for a single boolean answer.
		 *
		 * @param promptText
		 *            prompt to display to the user alongside of the input
		 *            field. Should be sufficient text to indicate what to
		 *            supply for this item.
		 */
		public YesNoType(string promptText) : base(promptText, false) {
		}

		public override void Clear() {
			value = false;
		}

		/*
		 * Get value
		 *
		 * @return the current value
		 */
		public virtual bool GetValue() {
			return value;
		}

		/*
		 * Set the new value.
		 *
		 * @param newValue
		 *            the new value
		 */
		public virtual void SetValue(bool newValue) {
			value = newValue;
		}
	}

	/* An advice message presented to the user, with no response required. */
	public class InformationalMessage : CredentialItem {
		/*
		 * Initialize an informational message.
		 *
		 * @param messageText
		 *            message to display to the user.
		 */
		public InformationalMessage(string messageText) : base(messageText, false) {
		}

		public override void Clear() {
			// Nothing to clear.
		}
	}

	/* Prompt for a username, which is not masked on input. */
	public class Username : CredentialItem.StringType {
		/* Initialize a new username item, with a default username prompt. */
		public Username() : base(JGitText.Get().credentialUsername, false) {
		}
	}

	/* Prompt for a password, which is masked on input. */
	public class Password : CredentialItem.CharArrayType {
		/* Initialize a new password item, with a default password prompt. */
		public Password() : base(JGitText.Get().credentialPassword, true) {
		}

		/*
		 * Initialize a new password item, with given prompt.
		 *
		 * @param msg
		 *            prompt message
		 */
		public Password(string msg) : base(msg, true) {
		}
	}
}
