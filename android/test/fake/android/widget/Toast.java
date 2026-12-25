package android.widget;
public class Toast { public static final int LENGTH_LONG=1; public static String last=""; String s; public static Toast makeText(android.content.Context c,CharSequence s,int l){Toast t=new Toast();t.s=s.toString();return t;} public void show(){last=s;} }
