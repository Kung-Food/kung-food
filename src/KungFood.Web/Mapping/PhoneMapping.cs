using KungFood.Contracts;
using KungFood.Domain.OAuth;

namespace KungFood.Web.Mapping;

internal static class PhoneMapping
{
    public static PhoneDetail ToDetail(this Phone phone) =>
        new(phone.Id, phone.Name, phone.SignedInAt, phone.LastUsedAt);
}
