namespace NGit.Api.Errors;

using Sharpen;

/*
 * Thrown from StashApplyCommand when stash apply fails
 */
public class StashApplyFailureException : GitAPIException {
	/*
	 * Constructor for StashApplyFailureException
	 *
	 * @param message
	 *            error message
	 * @param cause
	 *            a {@link java.lang.Throwable}
	 * @since 4.1
	 */
	public StashApplyFailureException(string message, System.Exception cause) : base(message, cause) {
	}

	/*
	 * Create a StashApplyFailedException
	 *
	 * @param message
	 *            error message
	 */
	public StashApplyFailureException(string message) : base(message) {
	}
}
