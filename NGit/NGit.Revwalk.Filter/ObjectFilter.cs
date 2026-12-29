namespace NGit.Revwalk.Filter;

using Sharpen;
using AnyObjectId = NGit.AnyObjectId;
using ObjectWalk = NGit.Revwalk.ObjectWalk;

/*
 * Selects interesting objects when walking.
 * <p>
 * Applications should install the filter on an ObjectWalk by
 * {@link org.eclipse.jgit.revwalk.ObjectWalk#setObjectFilter(ObjectFilter)}
 * prior to starting traversal.
 *
 * @since 4.0
 */
public abstract class ObjectFilter {
	/* Default filter that always returns true. */
	public static readonly ObjectFilter ALL = new ObjectFilter.AllFilter();

	internal sealed class AllFilter : ObjectFilter {
		public override bool Include(ObjectWalk walker, AnyObjectId o) {
			return true;
		}
	}

	/*
	 * Determine if the named object should be included in the walk.
	 *
	 * @param walker
	 *            the active walker this filter is being invoked from within.
	 * @param objid
	 *            the object currently being tested.
	 * @return {@code true} if the named object should be included in the walk.
	 * @throws org.eclipse.jgit.errors.MissingObjectException
	 *             an object the filter needed to consult to determine its
	 *             answer was missing
	 * @throws org.eclipse.jgit.errors.IncorrectObjectTypeException
	 *             an object the filter needed to consult to determine its
	 *             answer was of the wrong type
	 * @throws java.io.IOException
	 *             an object the filter needed to consult to determine its
	 *             answer could not be read.
	 */
	public abstract bool Include(ObjectWalk walker, AnyObjectId objid);
}
