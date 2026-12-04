using JobHunting.Domain.Entities;
using JobHunting.Domain.Primatives;
using System;
using System.Collections.Generic;
using System.Text;

namespace JobHunting.Domain.Repositories
{
    public interface ICompanyRepository : IRepository<Company, CompanyId>
    {
        Task<Company> GetOrCreateByNameAsync(string name, JobHunting.Domain.ValueObjects.Location? location, CancellationToken ct = default);
    }
}
