package mouseswitcher.tablet;
import android.app.Notification; import android.content.Context;
/** Stand-in: the real one is an Android service. */
class Keeper { static void start(Context c){} static Notification.Builder builder(Context c,String id,String n,int i){return new Notification.Builder(c);} }
class MainActivity { }
