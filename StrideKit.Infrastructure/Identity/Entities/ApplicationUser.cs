using Microsoft.AspNetCore.Identity;
using StrideKit.Domain.Entities;

namespace StrideKit.Infrastructure.Identity.Entities;

public class ApplicationUser : IdentityUser
{
    public IEnumerable<Shoe> Shoes {  get; set; }
}
