namespace WinFM.Core.Windows;

public enum ActivationMethod { Failed, Direct, AttachThreadInput, SyntheticInput }

public interface IWindowActivator
{
    ActivationMethod Activate(nint handle);
}
