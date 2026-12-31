namespace NGit.Revwalk.Filter;

using Sharpen;
using AnyObjectId = NGit.AnyObjectId;
using IncorrectObjectTypeException = NGit.Errors.IncorrectObjectTypeException;
using MissingObjectException = NGit.Errors.MissingObjectException;
using ObjectWalk = NGit.Revwalk.ObjectWalk;

/// <summary>Selects interesting objects when walking.</summary>
/// <remarks>
/// Applications should install the filter on an ObjectWalk by
/// <see cref="ObjectWalk.ObjectFilter"/>
/// prior to starting traversal.
/// </remarks>
public abstract class ObjectFilter {
	/// <summary>Default filter that always returns true.</summary>
	[Sharpen.JavaName("ALL")] public static readonly ObjectFilter All = new ObjectFilter.AllFilter();

	internal sealed class AllFilter : ObjectFilter {
		public override bool Include(ObjectWalk walker, AnyObjectId o) {
			return true;
		}
	}

	/// <summary>Determine if the named object should be included in the walk.</summary>
	/// <param name="walker">the active walker this filter is being invoked from within.</param>
	/// <param name="objid">the object currently being tested.</param>
	/// <returns><c>true</c> if the named object should be included in the walk.</returns>
	/// <exception cref="MissingObjectException">
	/// an object the filter needed to consult to determine its
	///             answer was missing
	/// </exception>
	/// <exception cref="IncorrectObjectTypeException">
	/// an object the filter needed to consult to determine its
	///             answer was of the wrong type
	/// </exception>
	/// <exception cref="System.IO.IOException">
	/// an object the filter needed to consult to determine its
	///             answer could not be read.
	/// </exception>
	public abstract bool Include(ObjectWalk walker, AnyObjectId objid);
}
