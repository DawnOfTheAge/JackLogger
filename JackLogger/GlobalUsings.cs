// Global using aliases to resolve ambiguities caused by UseWindowsForms bringing
// System.Drawing and System.Windows.Forms into scope alongside WPF types.

global using Application       = System.Windows.Application;
global using Color              = System.Windows.Media.Color;
global using ColorConverter     = System.Windows.Media.ColorConverter;
global using MessageBox         = System.Windows.MessageBox;
global using MessageBoxButton   = System.Windows.MessageBoxButton;
global using MessageBoxImage    = System.Windows.MessageBoxImage;
global using MessageBoxResult   = System.Windows.MessageBoxResult;
global using Binding            = System.Windows.Data.Binding;
