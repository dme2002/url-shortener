namespace UrlShortener.Application.Common;

public static class Errors
{
    public static readonly Error UrlRequired =
        new(ErrorType.Validation, "url.required", "La URL es obligatoria.");

    public static readonly Error UrlTooLong =
        new(ErrorType.Validation, "url.too_long", "La URL no puede exceder 2048 caracteres.");

    public static readonly Error UrlInvalid =
        new(ErrorType.Validation, "url.invalid", "La URL debe ser absoluta y usar http o https.");

    public static readonly Error UrlSelfReference =
        new(ErrorType.Validation, "url.self_reference", "No se pueden acortar URLs de este mismo dominio.");

    public static readonly Error UrlBlocked =
        new(ErrorType.Validation, "url.blocked", "El dominio de destino no está permitido.");

    public static readonly Error AliasInvalid =
        new(ErrorType.Validation, "alias.invalid", "El alias solo admite letras, números, guion y guion bajo, entre 3 y 32 caracteres.");

    public static readonly Error AliasReserved =
        new(ErrorType.Validation, "alias.reserved", "Ese alias está reservado.");

    public static readonly Error AliasTaken =
        new(ErrorType.Conflict, "alias.taken", "Ese alias ya está en uso.");

    public static readonly Error ExpirationInPast =
        new(ErrorType.Validation, "expiration.past", "La fecha de expiración debe ser futura.");

    public static readonly Error LinkNotFound =
        new(ErrorType.NotFound, "link.not_found", "El link no existe.");

    public static readonly Error LinkExpired =
        new(ErrorType.Gone, "link.expired", "El link expiró.");

    public static readonly Error TimeZoneInvalid =
        new(ErrorType.Validation, "time_zone.invalid", "La zona horaria no existe. Usa un nombre IANA, por ejemplo America/Tegucigalpa.");

    public static readonly Error ApiKeyNameInvalid =
        new(ErrorType.Validation, "api_key.name_invalid", "El nombre de la clave es obligatorio y no puede exceder 100 caracteres.");

    public static readonly Error ApiKeyNameTaken =
        new(ErrorType.Conflict, "api_key.name_taken", "Ya existe una clave con ese nombre.");

    public static readonly Error ApiKeyNotFound =
        new(ErrorType.NotFound, "api_key.not_found", "No hay una clave activa con ese nombre.");
}
