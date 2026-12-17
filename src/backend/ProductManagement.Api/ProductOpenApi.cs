using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;
using ProductManagement.Api.Products;
using ProductManagement.Application.Products;

namespace ProductManagement.Api;

internal static class ProductOpenApi
{
    public static void Configure(OpenApiOptions options)
    {
        options.AddSchemaTransformer((schema, context, _) =>
        {
            var type = context.JsonTypeInfo.Type;
            if (type == typeof(CreateProductRequest) || type == typeof(UpdateProductRequest) || type == typeof(ProductDto))
            {
                DescribeProduct(schema);
            }
            else if (typeof(ProblemDetails).IsAssignableFrom(type) && schema.Properties is { } properties)
            {
                properties["code"] = new OpenApiSchema { Type = JsonSchemaType.String };
                properties["traceId"] = new OpenApiSchema { Type = JsonSchemaType.String };
                if (type == typeof(ValidationProblemDetails))
                {
                    schema.Examples = [new JsonObject
                    {
                        ["status"] = 400,
                        ["title"] = "One or more validation errors occurred.",
                        ["code"] = "validation_failed",
                        ["traceId"] = "example",
                        ["errors"] = new JsonObject { ["name"] = new JsonArray("A required value is missing or invalid.") }
                    }];
                }
            }

            return Task.CompletedTask;
        });

        options.AddOperationTransformer((operation, context, _) =>
        {
            foreach (var parameter in operation.Parameters ?? [])
            {
                if (parameter.Schema is not OpenApiSchema schema)
                {
                    continue;
                }

                switch (parameter.Name)
                {
                    case "id":
                        schema.Minimum = "100000";
                        schema.Maximum = "999999";
                        break;
                    case "quantity":
                    case "min":
                    case "max":
                        schema.Minimum = parameter.Name == "quantity" ? "1" : "0";
                        schema.Maximum = "2147483647";
                        break;
                    case "name":
                        schema.Description = "Up to 150 characters after trimming. %, _ and [ are literal.";
                        break;
                }
            }

            var action = context.Description.ActionDescriptor.RouteValues["action"];
            foreach (var (status, response) in operation.Responses!)
            {
                if (response is OpenApiResponse item)
                {
                    item.Description = status switch
                    {
                        "400" => "validation_failed: see errors by public field name.",
                        "404" => "product_not_found",
                        "409" when action == "Update" => "concurrency_conflict",
                        "409" when action == "AddStock" => "stock_overflow",
                        "409" when action == "DecrementStock" => "insufficient_stock",
                        "500" when action == "Create" => "identifier_capacity_exhausted or internal_error",
                        "500" => "internal_error",
                        _ => item.Description
                    };
                    if (status == "404" && item.Content?["application/problem+json"] is OpenApiMediaType media)
                    {
                        media.Example = new JsonObject
                        {
                            ["status"] = 404,
                            ["title"] = "Product not found.",
                            ["code"] = "product_not_found",
                            ["traceId"] = "example"
                        };
                    }

                    if (status == "201")
                    {
                        item.Headers = new Dictionary<string, IOpenApiHeader>
                        {
                            ["Location"] = new OpenApiHeader { Schema = new OpenApiSchema { Type = JsonSchemaType.String, Format = "uri" } }
                        };
                    }
                }
            }

            return Task.CompletedTask;
        });
    }

    private static void DescribeProduct(OpenApiSchema schema)
    {
        var fields = schema.Properties!;
        fields["name"] = new OpenApiSchema
        {
            Type = JsonSchemaType.String,
            Description = "1–150 characters after trimming.",
            Examples = ["Bench lens"]
        };
        fields["description"] = new OpenApiSchema
        {
            Type = JsonSchemaType.String | JsonSchemaType.Null,
            Description = "Optional; up to 1,000 characters after trimming."
        };
        fields["price"] = new OpenApiSchema
        {
            Type = JsonSchemaType.Number,
            Description = "EUR in whole cents.",
            Minimum = "0",
            Maximum = "9999999999999999.99",
            MultipleOf = 0.01m,
            Examples = [12.50m]
        };
        if (fields.ContainsKey("stock"))
        {
            fields["stock"] = new OpenApiSchema
            {
                Type = JsonSchemaType.Integer,
                Format = "int32",
                Minimum = "0",
                Maximum = "2147483647",
                Examples = [5]
            };
        }

        if (fields.ContainsKey("version"))
        {
            fields["version"] = new OpenApiSchema
            {
                Type = JsonSchemaType.String,
                Description = "Opaque Base64 version. Copy the latest value unchanged for PUT.",
                Pattern = "^[A-Za-z0-9+/]{10}[AEIMQUYcgkosw048]=$",
                Examples = ["AAAAAAAAAAE="]
            };
        }

        if (fields.ContainsKey("id"))
        {
            schema.Examples = [new JsonObject
            {
                ["id"] = 100000, ["name"] = "Bench lens", ["description"] = null, ["price"] = 12.50m,
                ["stock"] = 5, ["createdAtUtc"] = "2026-01-01T00:00:00Z", ["updatedAtUtc"] = null,
                ["version"] = "AAAAAAAAAAE="
            }];
            fields["id"] = new OpenApiSchema
            {
                Type = JsonSchemaType.Integer,
                Format = "int32",
                Minimum = "100000",
                Maximum = "999999",
                Examples = [100000]
            };
        }
    }
}
