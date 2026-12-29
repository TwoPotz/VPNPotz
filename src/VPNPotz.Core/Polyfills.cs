#if NETFRAMEWORK
namespace System.Runtime.CompilerServices
{
    static class IsExternalInit { } // Lets records compile on .NET Framework.
}
#endif
