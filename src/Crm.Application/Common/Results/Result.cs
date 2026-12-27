namespace Crm.Application.Common.Results;

// Result pattern: bir işlem ya başarılıdır ya da beklenen bir Error döner. Exception fırlatmak yerine
// hata DÖNÜŞ DEĞERİNİN parçasıdır; metodun imzası ("Task<Result<T>>") başarısız olabileceğini açıkça söyler,
// çağıran taraf hatayı görmezden gelemez. Exception'lar artık sadece BEKLENMEYEN durumlar için (DB çöktü, bug).
public class Result
{
    protected Result(Error? error) => Error = error;

    public Error? Error { get; }
    public bool IsSuccess => Error is null;

    public static Result Success() => new(null);
    public static Result Failure(Error error) => new(error);

    // Servislerde "return Error.NotFound(...)" yazabilmek için: Error → Result otomatik dönüşür
    public static implicit operator Result(Error error) => Failure(error);
}

public sealed class Result<T> : Result
{
    private readonly T? _value;

    private Result(T value) : base(null) => _value = value;
    private Result(Error error) : base(error) { }

    // Başarısız sonucun değerini okumaya çalışmak bir bug'dır → exception (sessizce null dönmesin)
    public T Value => IsSuccess
        ? _value!
        : throw new InvalidOperationException("Başarısız bir sonucun değeri okunamaz.");

    // "return response;" ve "return Error.NotFound(...);" ikisi de Result<T>'ye otomatik dönüşür
    public static implicit operator Result<T>(T value) => new(value);

    // C# arayüz tiplerinden (IReadOnlyList<T>) örtük dönüşüme izin vermez; o durumda açıkça çağrılır
    public static Result<T> From(T value) => new(value);
    public static implicit operator Result<T>(Error error) => new(error);
}
