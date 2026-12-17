namespace Platform.Contracts;

public interface IView<out T> { T Read(CallContext context); }
