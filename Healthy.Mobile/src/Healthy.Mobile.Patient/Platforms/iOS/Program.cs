using ObjCRuntime;
using UIKit;

namespace Healthy.Mobile.Patient;

public class Program
{
    // Point d'entrée de l'application iOS.
    private static void Main(string[] args)
    {
        UIApplication.Main(args, null, typeof(AppDelegate));
    }
}
