namespace Platform.Contracts;

public interface IWireCode<T> where T : struct, IWireCode<T>
{
    int Code { get; }
    static abstract explicit operator T(int code);
}
