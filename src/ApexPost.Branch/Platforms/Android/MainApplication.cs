using Android.App;
using Android.Runtime;

namespace ApexPost.Branch;

// Android refuses plain HTTP. The development API is reached over http://10.0.2.2, or http://localhost from a phone, so a
// Debug build, and only a Debug build, allows it for those two addresses.
#if DEBUG
[Application(NetworkSecurityConfig = "@xml/network_security_config")]
#else
[Application]
#endif
public class MainApplication(IntPtr handle, JniHandleOwnership ownership) : MauiApplication(handle, ownership)
{
    protected override MauiApp CreateMauiApp() => MauiProgram.CreateMauiApp();
}
