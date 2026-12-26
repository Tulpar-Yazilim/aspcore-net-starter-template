using System.Collections.Generic;
using System.Threading.Tasks;
using Core.Utilities.ElasticSearch.Models;
using Elastic.Clients.Elasticsearch.IndexManagement;

namespace Core.Utilities.ElasticSearch;

public interface IElasticSearch
{
    Task CreateNewIndexAsync(IndexModel indexModel);
    Task InsertAsync(ElasticSearchInsertUpdateModel model);
    Task InsertManyAsync(string indexName, object[] items);
    Task<IReadOnlyDictionary<string, IndexState>> GetIndexListAsync();

    Task<List<ElasticSearchGetModel<T>>> GetAllSearch<T>(SearchParameters parameters)
        where T : class;

    Task<List<ElasticSearchGetModel<T>>> GetSearchByField<T>(SearchByFieldParameters fieldParameters)
        where T : class;

    Task<List<ElasticSearchGetModel<T>>> GetSearchBySimpleQueryString<T>(SearchByQueryParameters queryParameters)
        where T : class;

    Task UpdateByElasticIdAsync(ElasticSearchInsertUpdateModel model);
    Task DeleteByElasticIdAsync(ElasticSearchModel model);
}
