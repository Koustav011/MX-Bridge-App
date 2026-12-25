package android.text.format;
public class DateFormat { public static java.text.DateFormat getTimeFormat(android.content.Context c){return new java.text.SimpleDateFormat("h:mm a",java.util.Locale.ENGLISH);} public static CharSequence format(CharSequence f,java.util.Date d){return new java.text.SimpleDateFormat(f.toString(),java.util.Locale.ENGLISH).format(d);} }
