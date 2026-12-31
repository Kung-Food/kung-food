using System.Text.Json.Nodes;

namespace KungFood.Web.Tests.ReleasedApps;

/// <summary>Which differences between the kept API document and the current one break a released app.</summary>
public class BreakingApiChangesRules
{
    private const string Operation = "POST /api/things/{thingId}";
    private const string Sent = Operation + ": request application/json body";
    private const string Read = Operation + ": answer 200 application/json body";

    private const string Base = """
        {
          "paths": {
            "/api/things/{thingId}": {
              "post": {
                "parameters": [
                  { "name": "thingId", "in": "path", "required": true, "schema": { "type": "string", "format": "uuid" } },
                  { "name": "q", "in": "query", "schema": { "type": "string" } },
                  { "name": "X-KF-Mode", "in": "header", "schema": { "type": "string" } }
                ],
                "requestBody": {
                  "required": true,
                  "content": { "application/json": { "schema": { "$ref": "#/components/schemas/Thing" } } }
                },
                "responses": {
                  "200": {
                    "description": "The thing.",
                    "content": { "application/json": { "schema": { "$ref": "#/components/schemas/Thing" } } }
                  },
                  "404": {
                    "description": "No such thing.",
                    "content": { "application/problem+json": { "schema": { "$ref": "#/components/schemas/Problem" } } }
                  }
                }
              }
            }
          },
          "components": {
            "schemas": {
              "Thing": {
                "type": "object",
                "required": [ "name" ],
                "properties": {
                  "name": { "type": "string" },
                  "note": { "type": [ "null", "string" ] },
                  "kind": { "enum": [ "a", "b" ] },
                  "size": { "type": "integer" },
                  "part": { "oneOf": [ { "type": "null" }, { "$ref": "#/components/schemas/Part" } ] },
                  "tags": { "type": "array", "items": { "type": "string" } },
                  "child": { "oneOf": [ { "type": "null" }, { "$ref": "#/components/schemas/Thing" } ] }
                }
              },
              "Part": { "type": "object", "properties": { "weight": { "type": "number" } } },
              "Problem": { "type": "object", "properties": { "title": { "type": "string" } } }
            }
          }
        }
        """;

    private static JsonObject CreateDocument(Action<JsonObject>? change = null)
    {
        var document = JsonNode.Parse(Base)!.AsObject();
        change?.Invoke(document);
        return document;
    }

    private static JsonObject FindOperation(JsonObject document) =>
        document["paths"]!["/api/things/{thingId}"]!["post"]!.AsObject();

    private static JsonObject FindThing(JsonObject document) =>
        document["components"]!["schemas"]!["Thing"]!.AsObject();

    private static JsonObject FindProperty(JsonObject document, string name) =>
        FindThing(document)["properties"]![name]!.AsObject();

    private static JsonArray FindParameters(JsonObject document) =>
        FindOperation(document)["parameters"]!.AsArray();

    private static JsonObject FindMedia(JsonObject content) =>
        content["content"]!["application/json"]!.AsObject();

    /// <summary>Changes the schema of the body the app sends and leaves the one it reads as it was.</summary>
    private static void ChangeSentOnly(JsonObject document, Action<JsonObject> change)
    {
        var copy = FindThing(document).DeepClone().AsObject();
        change(copy);
        document["components"]!["schemas"]!["SentThing"] = copy;
        FindMedia(FindOperation(document)["requestBody"]!.AsObject())["schema"] = Parse(
            """{ "$ref": "#/components/schemas/SentThing" }"""
        );
    }

    /// <summary>Changes the schema of the answer the app reads and leaves the one it sends as it was.</summary>
    private static void ChangeReadOnly(JsonObject document, Action<JsonObject> change)
    {
        var copy = FindThing(document).DeepClone().AsObject();
        change(copy);
        document["components"]!["schemas"]!["ReadThing"] = copy;
        FindMedia(FindOperation(document)["responses"]!["200"]!.AsObject())["schema"] = Parse(
            """{ "$ref": "#/components/schemas/ReadThing" }"""
        );
    }

    private static JsonNode Parse(string json) => JsonNode.Parse(json)!;

    private static void SetProperty(JsonObject thing, string name, string schema) =>
        thing["properties"]![name] = Parse(schema);

    private static async Task ExpectFindings(Action<JsonObject> change, params string[] expected) =>
        await ExpectFindingsBetween(CreateDocument(), CreateDocument(change), expected);

    private static async Task ExpectFindingsBetween(
        JsonObject kept,
        JsonObject now,
        params string[] expected
    )
    {
        var findings = BreakingApiChanges.Find(kept, now);

        await Assert.That(string.Join("\n", findings)).IsEqualTo(string.Join("\n", expected));
    }

    [Test]
    public async Task The_same_document_breaks_nothing() => await ExpectFindings(_ => { });

    [Test]
    public async Task Gains_alone_break_nothing() =>
        await ExpectFindings(document =>
        {
            document["paths"]!["/api/others"] = Parse("""{ "get": { "responses": {} } }""");
            FindParameters(document)
                .Add(
                    Parse("""{ "name": "since", "in": "query", "schema": { "type": "string" } }""")
                );
            FindOperation(document)["responses"]!["409"] = Parse("""{ "description": "Taken." }""");
            SetProperty(FindThing(document), "added", """{ "type": "string" }""");
        });

    [Test]
    public async Task A_break_in_an_operation_no_copy_holds_is_nothing_to_the_app()
    {
        static JsonObject AddOthers(string properties) =>
            CreateDocument(document =>
                document["paths"]!["/api/others"] = Parse(
                    $$"""
                    { "get": { "responses": { "200": { "content": { "application/json": {
                        "schema": { "type": "object", "properties": {{properties}} } } } } } } }
                    """
                )
            );

        var whole = AddOthers("""{ "x": { "type": "string" } }""");
        var broken = AddOthers("{ }");

        await ExpectFindingsBetween(
            whole,
            broken,
            "GET /api/others: answer 200 application/json body.x: gone."
        );
        await ExpectFindingsBetween(CreateDocument(), broken);
    }

    [Test]
    public async Task An_operation_that_is_gone_is_a_break() =>
        await ExpectFindings(
            document => document["paths"]!["/api/things/{thingId}"]!.AsObject().Remove("post"),
            Operation + ": the operation is gone."
        );

    [Test]
    public async Task An_operation_at_another_address_is_gone() =>
        await ExpectFindings(
            document =>
            {
                var paths = document["paths"]!.AsObject();
                var item = paths["/api/things/{thingId}"]!;
                paths.Remove("/api/things/{thingId}");
                paths["/api/objects/{thingId}"] = item;
            },
            Operation + ": the operation is gone."
        );

    [Test]
    public async Task A_path_parameter_under_another_name_is_the_same_one() =>
        await ExpectFindings(document =>
        {
            var paths = document["paths"]!.AsObject();
            var item = paths["/api/things/{thingId}"]!;
            paths.Remove("/api/things/{thingId}");
            paths["/api/things/{id}"] = item;
            item["post"]!["parameters"]![0]!["name"] = "id";
        });

    [Test]
    public async Task A_path_parameter_of_another_type_is_a_break() =>
        await ExpectFindings(
            document =>
                FindParameters(document)[0]!["schema"] = Parse(
                    """{ "type": "integer", "format": "uuid" }"""
                ),
            Operation + ": path parameter thingId: no longer takes string."
        );

    [Test]
    [Arguments(1, "query parameter q")]
    [Arguments(2, "header parameter X-KF-Mode")]
    public async Task A_parameter_that_is_gone_is_a_break(int index, string parameter) =>
        await ExpectFindings(
            document => FindParameters(document).RemoveAt(index),
            $"{Operation}: {parameter}: gone."
        );

    [Test]
    public async Task A_header_in_other_letters_is_the_same_header() =>
        await ExpectFindings(document => FindParameters(document)[2]!["name"] = "x-kf-mode");

    [Test]
    public async Task A_parameter_that_became_required_is_a_break() =>
        await ExpectFindings(
            document => FindParameters(document)[1]!["required"] = true,
            Operation + ": query parameter q: now required."
        );

    [Test]
    public async Task A_new_parameter_that_is_required_is_a_break() =>
        await ExpectFindings(
            document =>
                FindParameters(document)
                    .Add(Parse("""{ "name": "since", "in": "query", "required": true }""")),
            Operation + ": query parameter since: new and required."
        );

    [Test]
    public async Task A_parameter_that_takes_less_is_a_break() =>
        await ExpectFindings(
            document =>
                FindParameters(document)[1]!["schema"] = Parse(
                    """{ "enum": [ "a" ], "type": "string" }"""
                ),
            Operation + ": query parameter q: now takes only the listed values."
        );

    [Test]
    public async Task A_request_body_that_is_gone_is_a_break() =>
        await ExpectFindings(
            document => FindOperation(document).Remove("requestBody"),
            Operation + ": request body: gone."
        );

    [Test]
    public async Task A_request_body_that_became_required_is_a_break()
    {
        var kept = CreateDocument(document =>
            FindOperation(document)["requestBody"]!.AsObject().Remove("required")
        );

        await ExpectFindingsBetween(
            kept,
            CreateDocument(),
            Operation + ": request body: now required."
        );
        await ExpectFindingsBetween(CreateDocument(), kept);
    }

    [Test]
    public async Task A_new_request_body_is_a_break_only_when_it_is_required()
    {
        var kept = CreateDocument(document => FindOperation(document).Remove("requestBody"));
        var optional = CreateDocument(document =>
            FindOperation(document)["requestBody"]!.AsObject().Remove("required")
        );

        await ExpectFindingsBetween(
            kept,
            CreateDocument(),
            Operation + ": request body: now required."
        );
        await ExpectFindingsBetween(kept, optional);
    }

    [Test]
    public async Task A_request_media_type_that_is_gone_is_a_break() =>
        await ExpectFindings(
            document =>
                FindOperation(document)["requestBody"]!["content"] = Parse(
                    """{ "text/json": {} }"""
                ),
            Operation + ": request application/json: no longer taken."
        );

    [Test]
    public async Task A_success_status_that_is_gone_or_new_is_a_break() =>
        await ExpectFindings(
            document =>
            {
                var responses = FindOperation(document)["responses"]!.AsObject();
                var ok = responses["200"]!;
                responses.Remove("200");
                responses["201"] = ok;
            },
            Operation + ": answer 200: gone.",
            Operation + ": answer 201: new."
        );

    [Test]
    public async Task A_problem_answer_may_change_as_it_likes() =>
        await ExpectFindings(document =>
        {
            var responses = FindOperation(document)["responses"]!.AsObject();
            responses.Remove("404");
            responses["500"] = Parse("""{ "content": { "text/plain": {} } }""");
        });

    [Test]
    public async Task An_answer_without_its_body_is_a_break() =>
        await ExpectFindings(
            document => FindOperation(document)["responses"]!["200"]!.AsObject().Remove("content"),
            Operation + ": answer 200: no longer has a body."
        );

    [Test]
    public async Task An_answer_in_another_media_type_is_a_break() =>
        await ExpectFindings(
            document =>
                FindOperation(document)["responses"]!["200"]!["content"] = Parse(
                    """{ "text/json": {} }"""
                ),
            Operation + ": answer 200 application/json: gone."
        );

    [Test]
    public async Task A_field_that_is_gone_is_a_break_both_ways() =>
        await ExpectFindings(
            document => FindThing(document)["properties"]!.AsObject().Remove("note"),
            Sent + ".note: gone.",
            Read + ".note: gone."
        );

    [Test]
    public async Task A_field_that_became_required_is_a_break_only_when_sent() =>
        await ExpectFindings(
            document => FindThing(document)["required"] = Parse("""[ "name", "size" ]"""),
            Sent + ".size: now required."
        );

    [Test]
    public async Task A_new_required_field_is_a_break_only_when_sent() =>
        await ExpectFindings(
            document =>
            {
                SetProperty(FindThing(document), "added", """{ "type": "string" }""");
                FindThing(document)["required"] = Parse("""[ "name", "added" ]""");
            },
            Sent + ".added: now required."
        );

    [Test]
    public async Task A_field_that_is_not_always_there_any_more_is_a_break_only_when_read() =>
        await ExpectFindings(
            document => FindThing(document).Remove("required"),
            Read + ".name: no longer always there."
        );

    [Test]
    public async Task A_type_no_longer_taken_is_a_break_when_sent() =>
        await ExpectFindings(
            document =>
                ChangeSentOnly(document, thing =>
                    SetProperty(thing, "name", """{ "type": "integer" }""")
                ),
            Sent + ".name: no longer takes string."
        );

    [Test]
    public async Task A_type_taken_besides_is_a_break_only_when_read() =>
        await ExpectFindings(
            document =>
                SetProperty(FindThing(document), "name", """{ "type": [ "string", "boolean" ] }"""),
            Read + ".name: may now be boolean."
        );

    [Test]
    public async Task A_whole_number_that_may_now_have_a_fraction_is_a_break_only_when_read() =>
        await ExpectFindings(
            document => SetProperty(FindThing(document), "size", """{ "type": "number" }"""),
            Read + ".size: may now be number."
        );

    [Test]
    public async Task A_number_that_must_now_be_whole_is_a_break_only_when_sent() =>
        await ExpectFindings(
            document =>
                document["components"]!["schemas"]!["Part"]!["properties"]!["weight"] = Parse(
                    """{ "type": "integer" }"""
                ),
            Sent + ".part.weight: no longer takes number."
        );

    [Test]
    public async Task A_value_that_may_now_be_of_any_type_is_a_break_only_when_read() =>
        await ExpectFindings(
            document => SetProperty(FindThing(document), "name", "{ }"),
            Read + ".name: may now be of any type."
        );

    [Test]
    public async Task A_value_of_any_type_that_is_now_of_one_is_a_break_only_when_sent()
    {
        var kept = CreateDocument(document => SetProperty(FindThing(document), "name", "{ }"));

        await ExpectFindingsBetween(kept, CreateDocument(), Sent + ".name: now takes only string.");
    }

    [Test]
    public async Task Null_is_a_break_to_gain_when_read_and_to_lose_when_sent()
    {
        var withoutNull = CreateDocument(document =>
            SetProperty(FindThing(document), "note", """{ "type": "string" }""")
        );

        await ExpectFindingsBetween(
            withoutNull,
            CreateDocument(),
            Read + ".note: may now be null."
        );
        await ExpectFindingsBetween(
            CreateDocument(),
            withoutNull,
            Sent + ".note: no longer takes null."
        );
    }

    [Test]
    public async Task A_referenced_value_that_gains_or_loses_null_is_reported_the_same_way()
    {
        var withoutNull = CreateDocument(document =>
            SetProperty(FindThing(document), "part", """{ "$ref": "#/components/schemas/Part" }""")
        );

        await ExpectFindingsBetween(
            withoutNull,
            CreateDocument(),
            Read + ".part: may now be null."
        );
        await ExpectFindingsBetween(
            CreateDocument(),
            withoutNull,
            Sent + ".part: no longer takes null."
        );
    }

    [Test]
    public async Task Null_written_as_a_type_or_as_a_branch_is_the_same()
    {
        var asType = CreateDocument(document =>
            SetProperty(
                FindThing(document),
                "part",
                """{ "type": [ "null", "object" ], "properties": { "weight": { "type": "number" } } }"""
            )
        );

        await ExpectFindingsBetween(CreateDocument(), asType);
        await ExpectFindingsBetween(asType, CreateDocument());
    }

    [Test]
    public async Task A_listed_value_that_is_gone_is_a_break_only_when_sent() =>
        await ExpectFindings(
            document => SetProperty(FindThing(document), "kind", """{ "enum": [ "a" ] }"""),
            Sent + ".kind: no longer takes the value \"b\"."
        );

    [Test]
    public async Task A_new_listed_value_is_a_break_only_when_read() =>
        await ExpectFindings(
            document =>
                SetProperty(FindThing(document), "kind", """{ "enum": [ "a", "b", "c" ] }"""),
            Read + ".kind: may now be the value \"c\"."
        );

    [Test]
    public async Task A_list_of_values_is_a_break_to_add_when_sent_and_to_drop_when_read()
    {
        var unlisted = CreateDocument(document =>
            SetProperty(FindThing(document), "kind", """{ "type": "string" }""")
        );

        await ExpectFindingsBetween(
            CreateDocument(),
            unlisted,
            Read + ".kind: no longer limited to the listed values."
        );
        await ExpectFindingsBetween(
            unlisted,
            CreateDocument(),
            Sent + ".kind: now takes only the listed values."
        );
    }

    [Test]
    [Arguments("""[ "a", "b" ]""", "string")]
    [Arguments("[ 1, 2 ]", "integer")]
    [Arguments("[ 1.5 ]", "number")]
    [Arguments("[ true ]", "boolean")]
    public async Task A_type_written_beside_the_values_that_already_had_it_is_no_change(
        string values,
        string type
    )
    {
        var typeless = CreateDocument(document =>
            SetProperty(FindThing(document), "kind", $$"""{ "enum": {{values}} }""")
        );
        var typed = CreateDocument(document =>
            SetProperty(
                FindThing(document),
                "kind",
                $$"""{ "type": "{{type}}", "enum": {{values}} }"""
            )
        );

        await ExpectFindingsBetween(typeless, typed);
        await ExpectFindingsBetween(typed, typeless);
    }

    [Test]
    public async Task A_list_of_values_of_another_type_is_a_change_of_type()
    {
        var kept = CreateDocument(document =>
            SetProperty(FindThing(document), "name", """{ "type": "boolean" }""")
        );
        var now = CreateDocument(document =>
            SetProperty(FindThing(document), "name", """{ "enum": [ "a" ] }""")
        );

        await ExpectFindingsBetween(
            kept,
            now,
            Sent + ".name: no longer takes boolean.",
            Sent + ".name: now takes only the listed values.",
            Read + ".name: may now be string."
        );
    }

    [Test]
    public async Task Null_among_the_listed_values_is_null()
    {
        var withNull = CreateDocument(document =>
            SetProperty(FindThing(document), "kind", """{ "enum": [ "a", "b", null ] }""")
        );

        await ExpectFindingsBetween(CreateDocument(), withNull, Read + ".kind: may now be null.");
        await ExpectFindingsBetween(
            withNull,
            CreateDocument(),
            Sent + ".kind: no longer takes null."
        );
    }

    [Test]
    public async Task The_items_of_an_array_are_compared() =>
        await ExpectFindings(
            document =>
                SetProperty(
                    FindThing(document),
                    "tags",
                    """{ "type": "array", "items": { "type": "boolean" } }"""
                ),
            Sent + ".tags[]: no longer takes string.",
            Read + ".tags[]: may now be boolean."
        );

    [Test]
    public async Task A_schema_that_is_no_longer_there_is_a_break() =>
        await ExpectFindings(
            document => FindProperty(document, "tags").Remove("items"),
            Sent + ".tags[]: no longer described.",
            Read + ".tags[]: no longer described."
        );

    [Test]
    public async Task A_new_schema_is_a_break_only_when_sent()
    {
        var kept = CreateDocument(document => FindProperty(document, "tags").Remove("items"));

        await ExpectFindingsBetween(
            kept,
            CreateDocument(),
            Sent + ".tags[]: now limited by a schema."
        );
    }

    [Test]
    public async Task Null_is_compared_where_a_schema_refers_back_to_itself()
    {
        var withoutNull = CreateDocument(document =>
            SetProperty(
                FindThing(document),
                "child",
                """{ "$ref": "#/components/schemas/Thing" }"""
            )
        );

        await ExpectFindingsBetween(
            withoutNull,
            CreateDocument(),
            Read + ".child: may now be null."
        );
        await ExpectFindingsBetween(
            CreateDocument(),
            withoutNull,
            Sent + ".child: no longer takes null."
        );
    }

    [Test]
    public async Task A_form_that_is_no_longer_taken_is_a_break_only_when_sent()
    {
        var both = CreateDocument(document =>
            SetProperty(
                FindThing(document),
                "name",
                """{ "oneOf": [ { "type": "string" }, { "type": "boolean" } ] }"""
            )
        );
        var one = CreateDocument();

        await ExpectFindingsBetween(both, one, Sent + ".name: no longer takes the form 2.");
        await ExpectFindingsBetween(one, both, Read + ".name: may now take the form 2.");
    }

    [Test]
    public async Task A_referenced_form_is_named_in_the_finding()
    {
        var both = CreateDocument(document =>
            SetProperty(
                FindThing(document),
                "name",
                """{ "oneOf": [ { "type": "string" }, { "$ref": "#/components/schemas/Part" } ] }"""
            )
        );

        await ExpectFindingsBetween(
            both,
            CreateDocument(),
            Sent + ".name: no longer takes the form Part."
        );
    }

    private const string Form =
        """{ "type": "object", "properties": { "first": { "type": "string" } } }""";
    private const string Second =
        """{ "type": "object", "properties": { "second": { "type": "string" } } }""";

    private static JsonObject CreateUpload(string schema) =>
        CreateDocument(document =>
            FindMedia(FindOperation(document)["requestBody"]!.AsObject())["schema"] = Parse(schema)
        );

    [Test]
    public async Task An_optional_field_added_to_a_form_as_another_part_breaks_nothing() =>
        await ExpectFindingsBetween(
            CreateUpload(Form),
            CreateUpload($$"""{ "allOf": [ {{Form}}, {{Second}} ] }""")
        );

    [Test]
    public async Task A_required_field_added_to_a_form_as_another_part_is_one_break()
    {
        var required = Second.Replace(
            "\"properties\"",
            "\"required\": [ \"second\" ], \"properties\""
        );

        await ExpectFindingsBetween(
            CreateUpload(Form),
            CreateUpload($$"""{ "allOf": [ {{Form}}, {{required}} ] }"""),
            Sent + ".second: now required."
        );
    }

    [Test]
    public async Task A_schema_alone_in_allOf_is_that_schema()
    {
        var wrapped = CreateUpload("""{ "allOf": [ { "$ref": "#/components/schemas/Thing" } ] }""");

        await ExpectFindingsBetween(CreateDocument(), wrapped);
        await ExpectFindingsBetween(wrapped, CreateDocument());
    }

    [Test]
    public async Task A_field_of_one_part_of_allOf_that_is_gone_is_a_break() =>
        await ExpectFindingsBetween(
            CreateUpload($$"""{ "allOf": [ {{Form}}, {{Second}} ] }"""),
            CreateUpload(Form),
            Sent + ".second: gone."
        );

    [Test]
    public async Task A_rule_that_parts_of_allOf_disagree_on_is_still_compared()
    {
        static string Write(string format) =>
            $$"""{ "allOf": [ { "type": "string", "format": "a" }, { "format": "{{format}}" } ] }""";

        await ExpectFindingsBetween(
            CreateUpload(Write("b")),
            CreateUpload(Write("c")),
            Sent + ": format changed."
        );
    }

    [Test]
    [Arguments("oneOf")]
    [Arguments("anyOf")]
    public async Task Null_gained_or_lost_inside_one_of_several_forms_is_seen(string keyword)
    {
        JsonObject Write(string first) =>
            CreateDocument(document =>
                SetProperty(
                    FindThing(document),
                    "name",
                    $$"""{ "{{keyword}}": [ {{first}}, { "type": "boolean" } ] }"""
                )
            );

        var withoutNull = Write("""{ "type": "string" }""");
        var asType = Write("""{ "type": [ "null", "string" ] }""");
        var asForm = Write("""{ "type": "null" }, { "type": "string" }""");

        await ExpectFindingsBetween(withoutNull, asType, Read + ".name: may now be null.");
        await ExpectFindingsBetween(asType, withoutNull, Sent + ".name: no longer takes null.");
        await ExpectFindingsBetween(asType, asForm);
        await ExpectFindingsBetween(asForm, asType);
    }

    [Test]
    public async Task Fields_beside_several_forms_are_compared()
    {
        static JsonObject Write(string properties) =>
            CreateDocument(document =>
                SetProperty(
                    FindThing(document),
                    "name",
                    $$"""{ "oneOf": [ { "type": "object" }, { "type": "string" } ], "properties": {{properties}} }"""
                )
            );

        await ExpectFindingsBetween(
            Write("""{ "x": { "type": "string" } }"""),
            Write("{ }"),
            Sent + ".name.x: gone.",
            Read + ".name.x: gone."
        );
    }

    [Test]
    public async Task The_items_of_a_stream_are_compared()
    {
        static JsonObject Write(string type) =>
            CreateDocument(document =>
            {
                document["components"]!["schemas"]!["Line"] = Parse($$"""{ "type": "{{type}}" }""");
                FindMedia(FindOperation(document)["responses"]!["200"]!.AsObject())["itemSchema"] =
                    Parse("""{ "$ref": "#/components/schemas/Line" }""");
            });

        await ExpectFindingsBetween(
            Write("string"),
            Write("boolean"),
            Operation + ": answer 200 application/json item: may now be boolean."
        );
    }

    [Test]
    public async Task Another_rule_of_a_media_type_is_reported_as_changed() =>
        await ExpectFindings(
            document =>
                FindMedia(FindOperation(document)["requestBody"]!.AsObject())["encoding"] = Parse(
                    "{ }"
                ),
            Operation + ": request application/json: encoding changed."
        );

    [Test]
    [Arguments(1, "style", "\"form\"")]
    [Arguments(1, "explode", "true")]
    [Arguments(2, "style", "\"simple\"")]
    [Arguments(2, "explode", "false")]
    public async Task The_default_way_of_writing_a_parameter_may_be_spelled_out(
        int index,
        string keyword,
        string value
    )
    {
        var spelled = CreateDocument(document =>
            FindParameters(document)[index]![keyword] = Parse(value)
        );

        await ExpectFindingsBetween(CreateDocument(), spelled);
        await ExpectFindingsBetween(spelled, CreateDocument());
    }

    [Test]
    [Arguments("style", "\"spaceDelimited\"", "style")]
    [Arguments("style", "\"spaceDelimited\"", "explode")]
    [Arguments("explode", "false", "explode")]
    public async Task A_parameter_written_another_way_is_a_break(
        string keyword,
        string value,
        string reported
    )
    {
        var findings = BreakingApiChanges.Find(
            CreateDocument(),
            CreateDocument(document => FindParameters(document)[1]![keyword] = Parse(value))
        );

        await Assert
            .That(findings)
            .Contains($"{Operation}: query parameter q: {reported} changed.");
    }

    [Test]
    public async Task A_schema_two_operations_share_is_reported_for_both()
    {
        static JsonObject Write(Action<JsonObject>? change = null) =>
            CreateDocument(document =>
            {
                document["paths"]!["/api/others"] = Parse(
                    """
                    { "get": { "responses": { "200": { "content": { "application/json": {
                        "schema": { "$ref": "#/components/schemas/Thing" } } } } } } }
                    """
                );
                change?.Invoke(document);
            });

        await ExpectFindingsBetween(
            Write(),
            Write(document => FindThing(document).Remove("required")),
            Read + ".name: no longer always there.",
            "GET /api/others: answer 200 application/json body.name: no longer always there."
        );
    }

    [Test]
    public async Task A_parameter_of_the_whole_path_is_a_parameter_of_its_operations()
    {
        var ofThePath = CreateDocument(document =>
        {
            var parameters = FindParameters(document);
            FindOperation(document).Remove("parameters");
            document["paths"]!["/api/things/{thingId}"]!["parameters"] = parameters;
        });
        var withoutOne = CreateDocument(document => FindParameters(document).RemoveAt(1));

        await ExpectFindingsBetween(CreateDocument(), ofThePath);
        await ExpectFindingsBetween(
            ofThePath,
            withoutOne,
            Operation + ": query parameter q: gone."
        );
    }

    [Test]
    public async Task Two_paths_that_differ_in_the_name_of_a_parameter_are_searched_for_the_operation() =>
        await ExpectFindingsBetween(
            CreateDocument(),
            CreateDocument(document =>
            {
                var paths = document["paths"]!.AsObject();
                var item = paths["/api/things/{thingId}"]!;
                paths.Remove("/api/things/{thingId}");
                paths["/api/things/{id}"] = Parse("""{ "get": { "responses": { } } }""");
                paths["/api/things/{thingId}"] = item;
            })
        );

    [Test]
    public async Task An_answer_written_once_and_referred_to_is_followed()
    {
        var shared = CreateDocument(document =>
        {
            var responses = FindOperation(document)["responses"]!.AsObject();
            var ok = responses["200"]!.DeepClone();
            document["components"]!["responses"] = new JsonObject { ["Thing"] = ok };
            responses["200"] = Parse("""{ "$ref": "#/components/responses/Thing" }""");
        });
        var withoutBody = CreateDocument(document =>
            FindOperation(document)["responses"]!["200"]!.AsObject().Remove("content")
        );

        await ExpectFindingsBetween(CreateDocument(), shared);
        await ExpectFindingsBetween(
            shared,
            withoutBody,
            Operation + ": answer 200: no longer has a body."
        );
    }

    [Test]
    public async Task A_redirect_is_an_answer_the_app_reads()
    {
        var redirects = CreateDocument(document =>
            FindOperation(document)["responses"]!["302"] = Parse(
                """{ "description": "Elsewhere." }"""
            )
        );

        await ExpectFindingsBetween(redirects, CreateDocument(), Operation + ": answer 302: gone.");
    }

    [Test]
    public async Task Words_about_a_value_may_change() =>
        await ExpectFindings(document =>
        {
            var name = FindProperty(document, "name");
            name["description"] = "Another description.";
            name["title"] = "A title";
            name["example"] = "Soup";
            name["examples"] = Parse("""[ "Stew" ]""");
            name["summary"] = "A summary";
            name["deprecated"] = true;
        });

    [Test]
    [Arguments("format", "\"date\"")]
    [Arguments("pattern", "\"^a\"")]
    [Arguments("additionalProperties", "false")]
    [Arguments("maxLength", "3")]
    public async Task Any_other_rule_on_a_value_is_reported_as_changed(
        string keyword,
        string value
    ) =>
        await ExpectFindings(
            document => FindProperty(document, "name")[keyword] = Parse(value),
            $"{Sent}.name: {keyword} changed.",
            $"{Read}.name: {keyword} changed."
        );

    [Test]
    public async Task The_values_of_a_dictionary_are_compared()
    {
        static void Add(JsonObject document, string type) =>
            SetProperty(
                FindThing(document),
                "name",
                $$"""{ "type": "object", "additionalProperties": { "type": "{{type}}" } }"""
            );

        await ExpectFindingsBetween(
            CreateDocument(document => Add(document, "string")),
            CreateDocument(document => Add(document, "boolean")),
            Sent + ".name{}: no longer takes string.",
            Read + ".name{}: may now be boolean."
        );
    }

    [Test]
    public async Task A_reference_to_a_schema_that_is_not_there_throws()
    {
        var broken = CreateDocument(document =>
            document["components"]!["schemas"]!.AsObject().Remove("Part")
        );

        await Assert
            .That(() => BreakingApiChanges.Find(CreateDocument(), broken))
            .Throws<InvalidOperationException>();
    }

    [Test]
    public async Task Null_in_a_shared_list_of_values_is_not_null_wherever_it_is_used()
    {
        static JsonObject Create(string kind, string values) =>
            CreateDocument(document =>
            {
                document["components"]!["schemas"]!["Kind"] = Parse($$"""{ "enum": {{values}} }""");
                SetProperty(FindThing(document), "kind", kind);
            });
        const string Plain = """{ "$ref": "#/components/schemas/Kind" }""";
        const string Nullable =
            """{ "oneOf": [ { "type": "null" }, { "$ref": "#/components/schemas/Kind" } ] }""";
        const string WithNull = """[ "a", "b", null ]""";

        await ExpectFindingsBetween(Create(Plain, """[ "a", "b" ]"""), Create(Plain, WithNull));
        await ExpectFindingsBetween(
            Create(Plain, WithNull),
            Create(Nullable, WithNull),
            Read + ".kind: may now be null."
        );
        await ExpectFindingsBetween(
            Create(Nullable, WithNull),
            Create(Plain, WithNull),
            Sent + ".kind: no longer takes null."
        );
    }

    [Test]
    public async Task An_address_of_the_same_form_does_not_stand_in_for_the_one_kept() =>
        await ExpectFindings(document =>
        {
            var paths = document["paths"]!.AsObject();
            var item = paths["/api/things/{thingId}"]!;
            paths.Remove("/api/things/{thingId}");
            paths["/api/things/{name}"] = Parse("""{ "post": { "responses": { } } }""");
            paths["/api/things/{thingId}"] = item;
        });

    [Test]
    public async Task Another_default_is_a_break_only_when_sent() =>
        await ExpectFindings(
            document => FindProperty(document, "size")["default"] = 5,
            Sent + ".size: default changed."
        );

    [Test]
    public async Task Each_parameter_of_a_path_is_compared_with_the_one_in_its_place()
    {
        static JsonObject Create(string first) =>
            CreateDocument(document =>
                document["paths"] = Parse(
                    $$"""
                    { "/api/{a}/{b}": { "get": { "responses": { }, "parameters": [
                      { "name": "a", "in": "path", "required": true, "schema": { "type": "{{first}}" } },
                      { "name": "b", "in": "path", "required": true, "schema": { "type": "string" } } ] } } }
                    """
                )
            );

        await ExpectFindingsBetween(
            Create("string"),
            Create("boolean"),
            "GET /api/{a}/{b}: path parameter a: no longer takes string."
        );
    }

    [Test]
    public async Task A_field_that_two_parts_of_allOf_give_is_compared_in_both()
    {
        static string Write(string format) => $$"""
            { "allOf": [
              { "type": "object", "properties": { "x": { "type": "string" } } },
              { "type": "object", "properties": { "x": { "format": "{{format}}" } } } ] }
            """;

        await ExpectFindingsBetween(
            CreateUpload(Write("a")),
            CreateUpload(Write("b")),
            Sent + ".x: format changed."
        );
    }

    [Test]
    public async Task A_required_field_that_is_gone_is_reported_once_each_way() =>
        await ExpectFindings(
            document =>
            {
                FindThing(document)["properties"]!.AsObject().Remove("name");
                FindThing(document).Remove("required");
            },
            Sent + ".name: gone.",
            Read + ".name: gone."
        );
}
