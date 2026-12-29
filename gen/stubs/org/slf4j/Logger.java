package org.slf4j;
/** Only the calls that JGit makes; so that the analysis knows the types. */
public interface Logger { void error(String m); void error(String m, Object... a); void error(String m, Throwable t); void warn(String m); void warn(String m, Object... a); void warn(String m, Throwable t); void info(String m); void info(String m, Object... a); void debug(String m); void debug(String m, Object... a); void debug(String m, Throwable t); boolean isDebugEnabled(); boolean isInfoEnabled(); }
