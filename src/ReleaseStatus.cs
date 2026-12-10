using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
namespace RengaKMD.Lab;
internal sealed partial class BetaWindow
{
    private static TextBlock Unavailable(string name,string reason){var t=Note("НЕДОСТУПНО — "+name+". "+reason);t.FontWeight=FontWeights.SemiBold;Ref(t,TextBlock.ForegroundProperty,UiError);return t;}
}
