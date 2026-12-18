namespace Platform.Contracts;

public interface ISnapshot<T> { T Save(); void Restore(T snapshot); }
