using System.Globalization;
using System.Text;
using Net.Code.DiffMatchPatch.Tool;

CultureInfo.DefaultThreadCurrentCulture = CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
Console.OutputEncoding = Encoding.UTF8;
return await NetdiffCommand.RunAsync(args, Console.Out, Console.Error);
