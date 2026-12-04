# SPDX-License-Identifier: GPL-3.0-only
add_test(
  NAME core.hello
  COMMAND "${CMAKE_COMMAND}"
    "-DCORE=$<TARGET_FILE:WinTkaa.Core>"
    -P "${CMAKE_CURRENT_SOURCE_DIR}/CoreSmoke.cmake"
)
set_tests_properties(core.hello PROPERTIES TIMEOUT 10)

add_executable(wintkaa_protocol_tests ProtocolTests.cpp)
target_compile_features(wintkaa_protocol_tests PRIVATE cxx_std_23)
target_link_libraries(wintkaa_protocol_tests PRIVATE wintkaa_contracts GTest::gtest_main)
add_test(NAME core.protocol COMMAND wintkaa_protocol_tests)
set_tests_properties(core.protocol PROPERTIES WORKING_DIRECTORY "${PROJECT_SOURCE_DIR}/shared/protocol" TIMEOUT 15)

add_executable(wintkaa_xaml_export_tests XamlDiagnosticExportsTests.cpp ../../src/core/shell/XamlDiagnosticExports.cpp)
target_compile_features(wintkaa_xaml_export_tests PRIVATE cxx_std_23)
target_include_directories(wintkaa_xaml_export_tests PRIVATE ../../src/core)
target_link_libraries(wintkaa_xaml_export_tests PRIVATE GTest::gtest_main)
add_test(NAME core.xaml_diagnostic_exports COMMAND wintkaa_xaml_export_tests)
set_tests_properties(core.xaml_diagnostic_exports PROPERTIES TIMEOUT 10)

if(WIN32)
  add_executable(wintkaa_shell_tests ShellDiscoveryTests.cpp)
  target_compile_features(wintkaa_shell_tests PRIVATE cxx_std_23)
  target_link_libraries(wintkaa_shell_tests PRIVATE wintkaa_shell_discovery GTest::gtest_main user32)
  add_test(NAME core.shell_discovery COMMAND wintkaa_shell_tests)
  set_tests_properties(core.shell_discovery PROPERTIES TIMEOUT 15)

  add_test(NAME core.shell_diagnostics COMMAND WinTkaa.Core --discover-taskbars)
  set_tests_properties(core.shell_diagnostics PROPERTIES TIMEOUT 15)

  add_test(NAME core.taskbar_inspection COMMAND "${CMAKE_COMMAND}"
    "-DCORE=$<TARGET_FILE:WinTkaa.Core>"
    -P "${CMAKE_CURRENT_SOURCE_DIR}/TaskbarInspectionSmoke.cmake")
  set_tests_properties(core.taskbar_inspection PROPERTIES TIMEOUT 15)
endif()
