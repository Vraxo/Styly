# Styly repository EditorConfig inventory

This is an inventory of the checked-in `.editorconfig`, not a claim that each
setting has an SDK code fix. All entries need SDK-version-specific verification;
the command described in [EditorConfig support](editorconfig-coverage.md) delegates
where the installed SDK has an applicable provider. Severity and naming entries
configure diagnostics rather than independently implement a fix.

Repeated identical keys in the same section are shown once. This table describes
the current repository configuration, not every possible EditorConfig property.

| Scope | Setting | Current value | Styly-native overlap |
| --- | --- | --- | --- |
| `[*.cs]` | `csharp_style_prefer_primary_constructors` | `false:suggestion` | Native `checks.avoid_primary_constructors` (partial; C# `--check` only) |
| `[*.cs]` | `csharp_indent_labels` | `one_less_than_current` | Native `format.spacing.indent_labels_one_level_less` (partial; opt-in) |
| `[*.cs]` | `csharp_using_directive_placement` | `outside_namespace:silent` | Native `format.usings.move_global_qualified_outside_namespace` (partial; opt-in) |
| `[*.cs]` | `csharp_prefer_simple_using_statement` | `true:suggestion` | Native `format.expressions.prefer_simple_using_statement` (partial; opt-in) |
| `[*.cs]` | `csharp_prefer_braces` | `true:silent` | Native `format.control_flow.braces` (partial; conservative skips) |
| `[*.cs]` | `csharp_style_namespace_declarations` | `file_scoped:silent` | Namespace conversion (limited) |
| `[*.cs]` | `csharp_style_prefer_method_group_conversion` | `true:silent` | Native `format.expressions.prefer_static_method_group` (partial; opt-in) |
| `[*.cs]` | `csharp_style_prefer_top_level_statements` | `true:silent` | Native `checks.prefer_top_level_entry_point` (partial; C# `--check` only) |
| `[*.cs]` | `csharp_prefer_system_threading_lock` | `true:suggestion` | Native `checks.prefer_dedicated_lock` (partial; C# `--check` only) |
| `[*.cs]` | `csharp_style_expression_bodied_methods` | `false:silent` | Native `format.expression_bodies.use_block_methods` (partial; opt-in) |
| `[*.cs]` | `csharp_style_expression_bodied_constructors` | `false:silent` | Native `format.expression_bodies.use_block_constructors` (partial; opt-in) |
| `[*.cs]` | `csharp_style_expression_bodied_operators` | `false:silent` | Native `format.expression_bodies.use_block_operators` (partial; opt-in) |
| `[*.cs]` | `csharp_style_expression_bodied_properties` | `true:silent` | Native `format.expression_bodies.use_expression_properties` (partial; opt-in) |
| `[*.cs]` | `csharp_style_expression_bodied_indexers` | `true:silent` | Native `format.expression_bodies.use_expression_indexers` (partial; opt-in) |
| `[*.cs]` | `csharp_style_expression_bodied_accessors` | `true:silent` | Native `format.expression_bodies.use_expression_accessors` (partial; opt-in) |
| `[*.cs]` | `csharp_style_expression_bodied_lambdas` | `true:silent` | Native `format.expression_bodies.use_expression_lambdas` (partial; opt-in) |
| `[*.cs]` | `csharp_style_expression_bodied_local_functions` | `false:silent` | Native `format.expression_bodies.use_block_local_functions` (partial; opt-in) |
| `[*.cs]` | `csharp_style_prefer_simple_property_accessors` | `true:suggestion` | Native `format.expression_bodies.prefer_simple_property_accessors` (partial; semantic binding required) |
| `[*.cs]` | `csharp_style_inlined_variable_declaration` | `true:suggestion` | Native `format.expressions.prefer_inline_integer_out_variable` (partial; opt-in) |
| `[*.cs]` | `csharp_style_deconstructed_variable_declaration` | `true:suggestion` | Native `checks.prefer_deconstructed_tuple` (partial; see formatting documentation) |
| `[*.cs]` | `csharp_style_var_for_built_in_types` | `false:none` | Variable type rewriting (partial, opt-in) |
| `[*.cs]` | `csharp_style_var_when_type_is_apparent` | `false:none` | Variable type rewriting (partial, opt-in) |
| `[*.cs]` | `csharp_style_var_elsewhere` | `false:none` | Variable type rewriting (partial, opt-in) |
| `[*.cs]` | `csharp_style_prefer_switch_expression` | `true:suggestion` | Native `format.expressions.prefer_integer_switch_expression` (partial; opt-in) |
| `[*.cs]` | `csharp_style_prefer_pattern_matching` | `true:silent` | Native `format.expressions.prefer_integer_or_pattern` (partial; opt-in) |
| `[*.cs]` | `csharp_style_pattern_matching_over_is_with_cast_check` | `true:suggestion` | Native `format.expressions.prefer_is_pattern_over_string_cast` (partial; opt-in) |
| `[*.cs]` | `csharp_style_pattern_matching_over_as_with_null_check` | `true:suggestion` | Native `format.expressions.prefer_is_pattern_over_string_as_null_check` (partial; opt-in) |
| `[*.cs]` | `csharp_style_prefer_not_pattern` | `true:suggestion` | Native `format.expressions.prefer_not_pattern` (partial; opt-in) |
| `[*.cs]` | `csharp_style_prefer_extended_property_pattern` | `true:suggestion` | Native `format.expressions.prefer_extended_property_pattern` (partial; opt-in) |
| `[*.cs]` | `csharp_style_allow_blank_line_after_token_in_conditional_expression_experimental` | `true:silent` | Native `format.whitespace.preserve_blank_lines_after_conditional_tokens` (partial; opt-in) |
| `[*.cs]` | `csharp_style_conditional_delegate_call` | `true:suggestion` | Native `checks.prefer_conditional_delegate_invocation` (partial; C# `--check` only) |
| `[*.cs]` | `csharp_style_throw_expression` | `true:suggestion` | Native `format.expressions.prefer_throw_expression_for_literal_return` (partial; opt-in) |
| `[*.cs]` | `csharp_style_prefer_null_check_over_type_check` | `true:suggestion` | Native `format.expressions.prefer_null_check_over_object_type_check` (partial; opt-in) |
| `[*.cs]` | `csharp_prefer_simple_default_expression` | `true:suggestion` | Native `format.expressions.prefer_simple_default_expression` (partial; opt-in) |
| `[*.cs]` | `csharp_style_prefer_local_over_anonymous_function` | `true:suggestion` | Native `checks.prefer_local_function` (partial; see formatting documentation) |
| `[*.cs]` | `csharp_style_prefer_index_operator` | `true:suggestion` | Native `format.expressions.prefer_index_for_last_string_character` (partial; opt-in) |
| `[*.cs]` | `csharp_style_prefer_range_operator` | `true:suggestion` | Native `format.expressions.prefer_range_for_literal_substring` (partial; opt-in) |
| `[*.cs]` | `csharp_style_implicit_object_creation_when_type_is_apparent` | `true:suggestion` | Native `format.expressions.prefer_target_typed_new` (partial; opt-in) |
| `[*.cs]` | `csharp_style_prefer_implicitly_typed_lambda_expression` | `true:suggestion` | Native `format.expressions.prefer_implicit_lambda_parameters` (partial; opt-in) |
| `[*.cs]` | `csharp_style_prefer_tuple_swap` | `true:suggestion` | Native `format.expressions.prefer_tuple_swap_for_integers` (partial; opt-in) |
| `[*.cs]` | `csharp_style_prefer_unbound_generic_type_in_nameof` | `true:suggestion` | Native `format.expressions.prefer_unbound_generic_in_nameof` (partial; opt-in) |
| `[*.cs]` | `csharp_style_prefer_utf8_string_literals` | `true:suggestion` | Native `checks.prefer_utf8_string_literal` (partial; see formatting documentation) |
| `[*.cs]` | `csharp_style_prefer_readonly_struct` | `true:suggestion` | Native `format.modifiers.prefer_readonly_empty_structs` (partial; opt-in) |
| `[*.cs]` | `csharp_style_allow_blank_line_after_token_in_arrow_expression_clause_experimental` | `true:silent` | Native `format.whitespace.preserve_blank_lines_after_arrow` (partial; opt-in) |
| `[*.cs]` | `csharp_style_allow_blank_line_after_colon_in_constructor_initializer_experimental` | `true:silent` | Native `format.whitespace.preserve_blank_lines_after_constructor_colon` (partial; opt-in) |
| `[*.cs]` | `csharp_style_allow_blank_lines_between_consecutive_braces_experimental` | `true:silent` | Native `format.whitespace.preserve_blank_lines_between_closing_braces` (partial; opt-in) |
| `[*.cs]` | `csharp_style_allow_embedded_statements_on_same_line_experimental` | `true:silent` | Native `format.whitespace.preserve_inline_if_invocation` (partial; opt-in) |
| `[*.cs]` | `csharp_style_prefer_readonly_struct_member` | `true:suggestion` | Native `format.modifiers.prefer_readonly_literal_struct_members` (partial; opt-in) |
| `[*.cs]` | `csharp_prefer_static_anonymous_function` | `true:suggestion` | Native `format.expressions.prefer_static_literal_lambdas` (partial; opt-in) |
| `[*.cs]` | `csharp_prefer_static_local_function` | `true:suggestion` | Native `format.expressions.prefer_static_literal_local_functions` (partial; opt-in) |
| `[*.cs]` | `csharp_style_unused_value_assignment_preference` | `discard_variable:suggestion` | Native `format.expressions.discard_unread_local_assignments` (partial; opt-in) |
| `[*.cs]` | `csharp_style_unused_value_expression_statement_preference` | `discard_variable:silent` | Native `format.expressions.discard_unused_invocation_results` (partial; opt-in) |
| `[*.cs]` | `dotnet_diagnostic.IDE0055.severity` | `suggestion` | Native `checks.formatting` (partial; C# `--check` only) |
| `[*.cs]` | `dotnet_diagnostic.IDE0058.severity` | `none` | Native `checks.ignored_invocation_result` (partial; C# `--check` only) |
| `[*.{cs,vb}]` | `dotnet_naming_rule.interface_should_be_begins_with_i.severity` | `suggestion` | Native `naming.interfaces` (partial C# naming check; no VB or renames) |
| `[*.{cs,vb}]` | `dotnet_naming_rule.interface_should_be_begins_with_i.symbols` | `interface` | Native `naming.interfaces` (partial C# naming check; no VB or renames) |
| `[*.{cs,vb}]` | `dotnet_naming_rule.interface_should_be_begins_with_i.style` | `begins_with_i` | Native `naming.interfaces` (partial C# naming check; no VB or renames) |
| `[*.{cs,vb}]` | `dotnet_naming_rule.types_should_be_pascal_case.severity` | `suggestion` | Native `naming.types` (partial C# naming check; no VB or renames) |
| `[*.{cs,vb}]` | `dotnet_naming_rule.types_should_be_pascal_case.symbols` | `types` | Native `naming.types` (partial C# naming check; no VB or renames) |
| `[*.{cs,vb}]` | `dotnet_naming_rule.types_should_be_pascal_case.style` | `pascal_case` | Native `naming.types` (partial C# naming check; no VB or renames) |
| `[*.{cs,vb}]` | `dotnet_naming_rule.non_field_members_should_be_pascal_case.severity` | `suggestion` | Native `naming.members` (partial C# naming check; no VB or renames) |
| `[*.{cs,vb}]` | `dotnet_naming_rule.non_field_members_should_be_pascal_case.symbols` | `non_field_members` | Native `naming.members` (partial C# naming check; no VB or renames) |
| `[*.{cs,vb}]` | `dotnet_naming_rule.non_field_members_should_be_pascal_case.style` | `pascal_case` | Native `naming.members` (partial C# naming check; no VB or renames) |
| `[*.{cs,vb}]` | `dotnet_naming_symbols.interface.applicable_kinds` | `interface` | Native `naming.interfaces` (partial C# naming check; no VB or renames) |
| `[*.{cs,vb}]` | `dotnet_naming_symbols.interface.applicable_accessibilities` | `public, internal, private, protected, protected_internal, private_protected` | Native `naming.interfaces` (partial C# naming check; no VB or renames) |
| `[*.{cs,vb}]` | `dotnet_naming_symbols.interface.required_modifiers` | `` | Native `naming.interfaces` (partial C# naming check; no VB or renames) |
| `[*.{cs,vb}]` | `dotnet_naming_symbols.types.applicable_kinds` | `class, struct, interface, enum` | Native `naming.types` (partial C# naming check; no VB or renames) |
| `[*.{cs,vb}]` | `dotnet_naming_symbols.types.applicable_accessibilities` | `public, internal, private, protected, protected_internal, private_protected` | Native `naming.types` (partial C# naming check; no VB or renames) |
| `[*.{cs,vb}]` | `dotnet_naming_symbols.types.required_modifiers` | `` | Native `naming.types` (partial C# naming check; no VB or renames) |
| `[*.{cs,vb}]` | `dotnet_naming_symbols.non_field_members.applicable_kinds` | `property, event, method` | Native `naming.members` (partial C# naming check; no VB or renames) |
| `[*.{cs,vb}]` | `dotnet_naming_symbols.non_field_members.applicable_accessibilities` | `public, internal, private, protected, protected_internal, private_protected` | Native `naming.members` (partial C# naming check; no VB or renames) |
| `[*.{cs,vb}]` | `dotnet_naming_symbols.non_field_members.required_modifiers` | `` | Native `naming.members` (partial C# naming check; no VB or renames) |
| `[*.{cs,vb}]` | `dotnet_naming_style.begins_with_i.required_prefix` | `I` | Native `naming.interfaces` (partial C# naming check; no VB or renames) |
| `[*.{cs,vb}]` | `dotnet_naming_style.begins_with_i.required_suffix` | `` | Native `naming.interfaces` (partial C# naming check; no VB or renames) |
| `[*.{cs,vb}]` | `dotnet_naming_style.begins_with_i.word_separator` | `` | Native `naming.interfaces` (partial C# naming check; no VB or renames) |
| `[*.{cs,vb}]` | `dotnet_naming_style.begins_with_i.capitalization` | `pascal_case` | Native `naming.interfaces` (partial C# naming check; no VB or renames) |
| `[*.{cs,vb}]` | `dotnet_naming_style.pascal_case.required_prefix` | `` | Native `naming.types` / `naming.members` (partial C# naming check; no VB or renames) |
| `[*.{cs,vb}]` | `dotnet_naming_style.pascal_case.required_suffix` | `` | Native `naming.types` / `naming.members` (partial C# naming check; no VB or renames) |
| `[*.{cs,vb}]` | `dotnet_naming_style.pascal_case.word_separator` | `` | Native `naming.types` / `naming.members` (partial C# naming check; no VB or renames) |
| `[*.{cs,vb}]` | `dotnet_naming_style.pascal_case.capitalization` | `pascal_case` | Native `naming.types` / `naming.members` (partial C# naming check; no VB or renames) |
| `[*.{cs,vb}]` | `dotnet_diagnostic.IDE0305.severity` | `warning` | Native `checks.prefer_collection_expression_for_array_to_list` (partial, report-only; not general fluent-chain coverage) |
| `[*.{cs,vb}]` | `dotnet_style_operator_placement_when_wrapping` | `beginning_of_line` | Native `format.logical_expressions.operator_placement` (partial; see formatting documentation) |
| `[*.{cs,vb}]` | `tab_width` | `4` | Native `format.whitespace.tab_width` (partial; see formatting documentation) |
| `[*.{cs,vb}]` | `indent_size` | `4` | Native `format.whitespace.indent_size` (partial; see formatting documentation) |
| `[*.{cs,vb}]` | `end_of_line` | `crlf` | Native `format.whitespace.line_endings` (trivia only) |
| `[*.{cs,vb}]` | `dotnet_style_coalesce_expression` | `true:suggestion` | Native `format.expressions.prefer_coalesce_for_null_parameter` (partial; opt-in) |
| `[*.{cs,vb}]` | `dotnet_style_collection_initializer` | `true:warning` | Native `format.expressions.prefer_list_integer_collection_initializer` (partial; opt-in) |
| `[*.{cs,vb}]` | `csharp_style_prefer_collection_expression` | `true:warning` | Collection expressions (partial, opt-in) |
| `[*.{cs,vb}]` | `dotnet_analyzer_diagnostic.category-Style.severity` | `warning` | Native `checks.categories.style` (partial; see formatting documentation) |
| `[*.{cs,vb}]` | `dotnet_analyzer_diagnostic.category-Performance.severity` | `warning` | Native `checks.categories.performance` (partial; see formatting documentation) |
| `[*.{cs,vb}]` | `dotnet_analyzer_diagnostic.severity` | `warning` | Native `checks.categories.default` (partial; see formatting documentation) |
| `[*.{cs,vb}]` | `dotnet_analyzer_diagnostic.category-Naming.severity` | `none` | Native `checks.categories.naming` (partial; see formatting documentation) |
| `[*.{cs,vb}]` | `dotnet_style_null_propagation` | `true:suggestion` | Native `format.expressions.prefer_null_conditional_for_string_length` (partial; opt-in) |
| `[*.{cs,vb}]` | `dotnet_style_prefer_is_null_check_over_reference_equality_method` | `true:suggestion` | Native `format.expressions.prefer_null_pattern_over_reference_equals` (partial; opt-in) |
| `[*.{cs,vb}]` | `dotnet_style_prefer_auto_properties` | `true:silent` | Native `checks.prefer_auto_property` (partial; C# `--check` only) |
| `[*.{cs,vb}]` | `dotnet_style_object_initializer` | `true:suggestion` | Native `format.expressions.prefer_integer_field_object_initializer` (partial; opt-in) |
| `[*.{cs,vb}]` | `dotnet_style_prefer_simplified_boolean_expressions` | `true:suggestion` | Native `format.expressions.prefer_simplified_boolean_expressions` (partial; opt-in) |
| `[*.{cs,vb}]` | `dotnet_style_prefer_conditional_expression_over_assignment` | `false:silent` | Native `format.expressions.prefer_if_over_boolean_conditional_assignment` (partial; opt-in) |
| `[*.{cs,vb}]` | `dotnet_style_prefer_conditional_expression_over_return` | `false:silent` | Native `format.expressions.prefer_if_over_boolean_conditional_return` (partial; opt-in) |
| `[*.{cs,vb}]` | `dotnet_style_explicit_tuple_names` | `true:suggestion` | Native `format.expressions.prefer_explicit_tuple_element_names` (partial; opt-in) |
| `[*.{cs,vb}]` | `dotnet_style_prefer_inferred_tuple_names` | `true:suggestion` | Native `format.expressions.prefer_inferred_tuple_names` (partial; opt-in) |
| `[*.{cs,vb}]` | `dotnet_style_prefer_inferred_anonymous_type_member_names` | `true:suggestion` | Native `format.expressions.prefer_inferred_anonymous_type_member_names` (partial; opt-in) |
| `[*.{cs,vb}]` | `dotnet_style_prefer_compound_assignment` | `true:suggestion` | Native `format.expressions.prefer_compound_assignment` (partial; opt-in) |
| `[*.{cs,vb}]` | `dotnet_style_prefer_simplified_interpolation` | `true:suggestion` | Native `format.expressions.prefer_simplified_interpolation` (partial; opt-in) |
| `[*.{cs,vb}]` | `dotnet_style_prefer_collection_expression` | `when_types_loosely_match:suggestion` | Collection expressions (partial, opt-in) |
| `[*.{cs,vb}]` | `dotnet_style_namespace_match_folder` | `true:suggestion` | Native `checks.namespace_matches_folder` (partial; C# `--check` only) |
| `[*.{cs,vb}]` | `dotnet_style_qualification_for_event` | `false:silent` | Native `format.qualification.omit_this_for_events` (partial; opt-in) |
| `[*.{cs,vb}]` | `dotnet_style_qualification_for_method` | `false:silent` | Native `format.qualification.omit_this_for_methods` (partial; opt-in) |
| `[*.{cs,vb}]` | `dotnet_style_qualification_for_property` | `false:silent` | Native `format.qualification.omit_this_for_properties` (partial; opt-in) |
| `[*.{cs,vb}]` | `dotnet_style_qualification_for_field` | `false:silent` | Native `format.qualification.omit_this_for_fields` (partial; opt-in) |
| `[*.{cs,vb}]` | `dotnet_style_parentheses_in_other_operators` | `never_if_unnecessary:silent` | Native `format.parentheses.remove_simple_operand_parentheses` (partial; opt-in) |
| `[*.{cs,vb}]` | `dotnet_style_parentheses_in_relational_binary_operators` | `always_for_clarity:silent` | Native `format.parentheses.add_relational_clarity` (partial; opt-in) |
| `[*.{cs,vb}]` | `dotnet_style_parentheses_in_other_binary_operators` | `always_for_clarity:silent` | Native `format.parentheses.add_other_binary_clarity` (partial; opt-in) |
| `[*.{cs,vb}]` | `dotnet_style_parentheses_in_arithmetic_binary_operators` | `always_for_clarity:silent` | Native `format.parentheses.add_arithmetic_clarity` (partial; opt-in) |
| `[*.{cs,vb}]` | `dotnet_code_quality_unused_parameters` | `all:suggestion` | Native `checks.unused_private_static_parameter` (partial; C# `--check` only) |
| `[*.{cs,vb}]` | `dotnet_style_allow_statement_immediately_after_block_experimental` | `true:silent` | Native `format.whitespace.preserve_adjacent_statement_after_block` (partial; opt-in) |
| `[*.{cs,vb}]` | `dotnet_style_allow_multiple_blank_lines_experimental` | `true:silent` | Native `format.whitespace.preserve_multiple_blank_lines` (partial; opt-in) |
| `[*.{cs,vb}]` | `dotnet_style_require_accessibility_modifiers` | `for_non_interface_members:silent` | Native `format.modifiers.add_internal_to_top_level_types` (partial; opt-in) |
| `[*.{cs,vb}]` | `dotnet_style_predefined_type_for_member_access` | `true:silent` | Native `format.predefined_types.prefer_keywords_in_member_access` (partial; opt-in) |
| `[*.{cs,vb}]` | `dotnet_style_predefined_type_for_locals_parameters_members` | `true:silent` | Native `format.predefined_types.prefer_keywords_in_declarations` (partial; opt-in) |
| `[*.{cs,vb}]` | `dotnet_style_readonly_field` | `true:suggestion` | Native `format.modifiers.prefer_readonly_unmodified_private_integer_fields` and `prefer_readonly_unused_private_fields` (partial; opt-in) |
