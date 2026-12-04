using JobHunting.Domain.Entities;
using JobHunting.Domain.Primatives;
using JobHunting.Domain.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using JobHunting.Domain.ValueObjects;
using System.Data;
using System.Security.Cryptography;
using System;
using System.Collections.Generic;
using System.Text;
using CompanyId = JobHunting.Domain.Primatives.CompanyId;

namespace JobHunting.Infrastructure.Persistence.Repositories
{
    public class CompanyRepository : BaseRepository<Company, CompanyId>, ICompanyRepository
    {
        public CompanyRepository(AppDbContext context) : base(context)
        {
        }

        public async Task<Company> GetOrCreateByNameAsync(string name, Location? location, CancellationToken ct = default)
        {
            if (_context.Database.CurrentTransaction is null)
                throw new InvalidOperationException("Company creation requires an active transaction.");

            var trimmedName = name.Trim();
            var normalizedName = trimmedName.ToUpperInvariant();
            var resource = "company:" + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(normalizedName)));

            // Serialize lookups for the same normalized name across API instances.
            await using (var command = _context.Database.GetDbConnection().CreateCommand())
            {
                command.Transaction = _context.Database.CurrentTransaction.GetDbTransaction();
                command.CommandText = "DECLARE @result int; EXEC @result = sp_getapplock @Resource = @resource, @LockMode = 'Exclusive', @LockOwner = 'Transaction', @LockTimeout = 15000; SELECT @result;";
                var parameter = command.CreateParameter();
                parameter.ParameterName = "@resource";
                parameter.DbType = DbType.String;
                parameter.Value = resource;
                command.Parameters.Add(parameter);

                var lockResult = Convert.ToInt32(await command.ExecuteScalarAsync(ct));
                if (lockResult < 0)
                    throw new TimeoutException($"Could not acquire the company creation lock (SQL result {lockResult}).");
            }

            var company = await _dbSet
                .Where(c => c.Name.Trim().ToUpper() == normalizedName)
                .OrderBy(c => c.CreatedAt)
                .FirstOrDefaultAsync(ct);
            if (company is not null)
                return company;

            company = Company.Create(trimmedName, location);
            await AddAsync(company, ct);
            return company;
        }
    }
}
