namespace NGit;

using Sharpen;

/// <summary>Parsed information about a checkout.</summary>
[Sharpen.JavaName("CheckoutEntry")]
public interface ICheckoutEntry {
	/// <summary>Get the name of the branch before checkout</summary>
	/// <value>the name of the branch before checkout</value>
	string FromBranch { get; }

	/// <summary>Get the name of the branch after checkout</summary>
	/// <value>the name of the branch after checkout</value>
	string ToBranch { get; }
}
