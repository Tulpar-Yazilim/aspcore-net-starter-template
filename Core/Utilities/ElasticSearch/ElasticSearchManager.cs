using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Core.Utilities.ElasticSearch.Models;
using Core.Exceptions;
using Elastic.Clients.Elasticsearch;
using Elastic.Clients.Elasticsearch.IndexManagement;
using Elastic.Clients.Elasticsearch.QueryDsl;
using Elastic.Transport;
using Elastic.Transport.Products.Elasticsearch;
using Microsoft.Extensions.Configuration;

namespace Core.Utilities.ElasticSearch;

public class ElasticSearchManager : IElasticSearch
{
    private readonly ElasticsearchClient _client;

    public ElasticSearchManager(IConfiguration configuration)
    {
        var settings = configuration.GetSection("ElasticSearchConfig").Get<ElasticSearchConfig>();
        var clientSettings = new ElasticsearchClientSettings(new System.Uri(settings.ConnectionString))
            .Authentication(new BasicAuthentication(settings.UserName, settings.Password));
        _client = new ElasticsearchClient(clientSettings);
    }

    public async Task CreateNewIndexAsync(IndexModel indexModel)
    {
        ValidateIndexName(indexModel.IndexName);

        var exists = await _client.Indices.ExistsAsync(indexModel.IndexName);
        if (exists.Exists)
            throw new ConflictException(Constants.Messages.AlreadyExist);

        var response = await _client.Indices.CreateAsync(indexModel.IndexName, c =>
        {
            c.Settings(s => s
                .NumberOfReplicas(indexModel.NumberOfReplicas)
                .NumberOfShards(indexModel.NumberOfShards));

            if (!string.IsNullOrEmpty(indexModel.AliasName))
                c.Aliases(a => a.Add(indexModel.AliasName, new Alias()));
        });

        EnsureSuccess(response);
    }

    public async Task DeleteByElasticIdAsync(ElasticSearchModel model)
    {
        ValidateIndexName(model.IndexName);
        var response = await _client.DeleteAsync(new DeleteRequest(model.IndexName, model.ElasticId));
        EnsureSuccess(response);
    }

    public async Task<List<ElasticSearchGetModel<T>>> GetAllSearch<T>(SearchParameters parameters)
        where T : class
    {
        ValidateIndexName(parameters.IndexName);
        var response = await _client.SearchAsync<T>(s => s
            .Indices(parameters.IndexName)
            .From(parameters.From)
            .Size(parameters.Size)
            .Query(q => q.MatchAll(_ => { })));

        return Map(response);
    }

    public async Task<IReadOnlyDictionary<string, IndexState>> GetIndexListAsync()
    {
        var response = await _client.Indices.GetAsync(new GetIndexRequest(Indices.All));
        return response.Indices;
    }

    public async Task<List<ElasticSearchGetModel<T>>> GetSearchByField<T>(SearchByFieldParameters fieldParameters)
        where T : class
    {
        ValidateIndexName(fieldParameters.IndexName);
        var response = await _client.SearchAsync<T>(s => s
            .Indices(fieldParameters.IndexName)
            .From(fieldParameters.From)
            .Size(fieldParameters.Size)
            .Query(q => q.Match(m => m
                .Field(fieldParameters.FieldName!)
                .Query(fieldParameters.Value)
                .Operator(Operator.And))));

        return Map(response);
    }

    public async Task<List<ElasticSearchGetModel<T>>> GetSearchBySimpleQueryString<T>(
        SearchByQueryParameters queryParameters)
        where T : class
    {
        ValidateIndexName(queryParameters.IndexName);
        var fields = (queryParameters.Fields ?? Array.Empty<string>()).Select(f => (Field)f).ToArray();

        var response = await _client.SearchAsync<T>(s => s
            .Indices(queryParameters.IndexName)
            .From(queryParameters.From)
            .Size(queryParameters.Size)
            .Query(q => q.SimpleQueryString(sqs => sqs
                .Fields(fields)
                .Query(queryParameters.Query)
                .Analyzer("standard")
                .DefaultOperator(Operator.Or)
                .MinimumShouldMatch("30%")
                .AnalyzeWildcard(false))));

        return Map(response);
    }

    public async Task InsertAsync(ElasticSearchInsertUpdateModel model)
    {
        ValidateIndexName(model.IndexName);
        var response = await _client.IndexAsync(model.Item, i => i
            .Index(model.IndexName)
            .Id(model.ElasticId)
            .Refresh(Refresh.True));

        EnsureSuccess(response);
    }

    public async Task InsertManyAsync(string indexName, object[] items)
    {
        ValidateIndexName(indexName);
        var response = await _client.BulkAsync(b => b
            .Index(indexName)
            .IndexMany(items));

        EnsureSuccess(response);
    }

    public async Task UpdateByElasticIdAsync(ElasticSearchInsertUpdateModel model)
    {
        ValidateIndexName(model.IndexName);
        var response = await _client.UpdateAsync<object, object>(model.IndexName, model.ElasticId,
            u => u.Doc(model.Item));

        EnsureSuccess(response);
    }

    private static List<ElasticSearchGetModel<T>> Map<T>(SearchResponse<T> response) where T : class =>
        response.Hits.Select(h => new ElasticSearchGetModel<T>
        {
            ElasticId = h.Id,
            Item = h.Source
        }).ToList();

    private static void EnsureSuccess(ElasticsearchResponse response)
    {
        if (!response.IsValidResponse)
            throw new InvalidOperationException("Elasticsearch: " +
                (response.ElasticsearchServerError?.Error?.Reason ?? response.DebugInformation));
    }

    private static void ValidateIndexName(string indexName)
    {
        if (string.IsNullOrEmpty(indexName))
            throw new ArgumentNullException(nameof(indexName), "Index name cannot be null or empty");
    }
}
