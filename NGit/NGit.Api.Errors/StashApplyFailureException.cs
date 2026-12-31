namespace NGit.Api.Errors;

using Sharpen;

/// <summary>Thrown from StashApplyCommand when stash apply fails</summary>
public class StashApplyFailureException : GitAPIException {
	/// <summary>Constructor for StashApplyFailureException</summary>
	/// <param name="message">error message</param>
	/// <param name="cause">a <c>java.lang.Throwable</c></param>
	public StashApplyFailureException(string message, System.Exception cause) : base(message, cause) {
	}

	/// <summary>Create a StashApplyFailedException</summary>
	/// <param name="message">error message</param>
	public StashApplyFailureException(string message) : base(message) {
	}
}
