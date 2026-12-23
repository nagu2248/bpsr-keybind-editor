using System.Text;
using KeybindEditor.Cli;
using KeybindEditor.Core;
using KeybindEditor.Core.GameFiles;

Console.OutputEncoding = Encoding.UTF8;
try
{
    return Commands.Run(Arguments.Parse(args), Console.Out);
}
catch (Exception error) when (error is UsageException or SaveFormatException or SaveRejectedException or GameDataException or IOException or UnauthorizedAccessException)
{
    Console.Error.WriteLine(error.Message);
    if (error is UsageException) Console.Error.WriteLine(Commands.Usage);
    return 1;
}
