/*
 * Copyright (C) 2014 Laurent Goujon <lgoujon@twitter.com> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Util;

using Sharpen;

/// <summary>Factory to detect which GSSManager implementation should be used.</summary>
public abstract class GSSManagerFactory {
	/// <summary>Auto-detects the GSSManager factory to use based on system.</summary>
	/// <returns>detected GSSManager factory</returns>
	public static GSSManagerFactory Detect() {
		return GSSManagerFactory.SunGSSManagerFactory.IsSupported() ? new GSSManagerFactory.SunGSSManagerFactory() : new GSSManagerFactory.DefaultGSSManagerFactory();
	}

	/// <summary>Returns a GSS Manager instance for the provided url</summary>
	/// <param name="url">the repository url</param>
	/// <returns>a GSSManager instance</returns>
	public abstract GSSManager NewInstance(URL url);

	/// <summary>
	/// DefaultGSSManagerFactory uses @link <c>GSSManager.getInstance()</c> but
	/// you might need to set
	/// <c>javax.security.auth.useSubjectCredsOnly</c> system property to
	/// <c>false</c> for authentication to work.
	/// </summary>
	internal class DefaultGSSManagerFactory : GSSManagerFactory {
		[Sharpen.JavaName("INSTANCE")] internal static readonly GSSManager Instance = GSSManager.GetInstance();

		public override GSSManager NewInstance(URL url) {
			return Instance;
		}
	}

	internal class SunGSSManagerFactory : GSSManagerFactory {
		internal static bool IS_SUPPORTED;

		internal static Sharpen.Constructor HTTP_CALLER_INFO_CONSTRUCTOR;

		internal static Sharpen.Constructor HTTP_CALLER_CONSTRUCTOR;

		internal static Sharpen.Constructor GSS_MANAGER_IMPL_CONSTRUCTOR;

		internal static void Init() {
			System.Type httpCallerInfoClazz = Classes.ForName("sun.net.www.protocol.http.HttpCallerInfo");
			//$NON-NLS-1$
			HTTP_CALLER_INFO_CONSTRUCTOR = Classes.GetConstructor(httpCallerInfoClazz, typeof(URL));
			System.Type httpCallerClazz = Classes.ForName("sun.security.jgss.HttpCaller");
			//$NON-NLS-1$
			HTTP_CALLER_CONSTRUCTOR = Classes.GetConstructor(httpCallerClazz, httpCallerInfoClazz);
			System.Type gssCallerClazz = Classes.ForName("sun.security.jgss.GSSCaller");
			//$NON-NLS-1$
			System.Type gssManagerImplClazz = Classes.ForName("sun.security.jgss.GSSManagerImpl");
			//$NON-NLS-1$
			GSS_MANAGER_IMPL_CONSTRUCTOR = Classes.GetConstructor(gssManagerImplClazz, gssCallerClazz);
		}

		/// <summary>Detects if SunGSSManagerProvider is supported by the system</summary>
		/// <returns>true if it is supported</returns>
		public static bool IsSupported() {
			return IS_SUPPORTED;
		}

		public override GSSManager NewInstance(URL url) {
			try {
				object httpCallerInfo = ((object)HTTP_CALLER_INFO_CONSTRUCTOR.NewInstance(url));
				object httpCaller = ((object)HTTP_CALLER_CONSTRUCTOR.NewInstance(httpCallerInfo));
				return (GSSManager)(object)((object)GSS_MANAGER_IMPL_CONSTRUCTOR.NewInstance(httpCaller));
			}
			catch (InstantiationException e) {
				throw new Sharpen.Error(Throwables.TextOf(e), e);
			}
			catch (IllegalAccessException e) {
				throw new Sharpen.Error(Throwables.TextOf(e), e);
			}
			catch (System.ArgumentException e) {
				throw new Sharpen.Error(Throwables.TextOf(e), e);
			}
			catch (InvocationTargetException e) {
				throw new Sharpen.Error(Throwables.TextOf(e), e);
			}
		}

		static SunGSSManagerFactory() {
			{
				try {
					Init();
					IS_SUPPORTED = true;
				}
				catch (System.Exception e) when (!Sharpen.Throwables.IsError(e)) {
					IS_SUPPORTED = false;
				}
			}
		}
	}
}
