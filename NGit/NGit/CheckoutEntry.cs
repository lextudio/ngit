namespace NGit;

using Sharpen;

/*
 * Parsed information about a checkout.
 *
 * @since 3.0
 */
public interface CheckoutEntry {
	/*
	 * Get the name of the branch before checkout
	 *
	 * @return the name of the branch before checkout
	 */
	string GetFromBranch();

	/*
	 * Get the name of the branch after checkout
	 *
	 * @return the name of the branch after checkout
	 */
	string GetToBranch();
}
