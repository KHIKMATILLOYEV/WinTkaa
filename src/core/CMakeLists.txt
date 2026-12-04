# SPDX-License-Identifier: GPL-3.0-only
add_library(wintkaa_contracts STATIC ipc/Protocol.cpp runtime/TaskbarAdapter.cpp)
target_include_directories(wintkaa_contracts PUBLIC "${CMAKE_CURRENT_SOURCE_DIR}")
target_link_libraries(wintkaa_contracts PUBLIC nlohmann_json::nlohmann_json)

add_executable(WinTkaa.Core Main.cpp)
target_link_libraries(WinTkaa.Core PRIVATE wintkaa_contracts)
set(core_targets wintkaa_contracts WinTkaa.Core)
if(WIN32)
  add_library(wintkaa_shell_discovery STATIC shell/ShellDiscovery.cpp shell/ShellWatcher.cpp)
  target_include_directories(wintkaa_shell_discovery PUBLIC "${CMAKE_CURRENT_SOURCE_DIR}")
  target_compile_definitions(wintkaa_shell_discovery PUBLIC WIN32_LEAN_AND_MEAN NOMINMAX _WIN32_WINNT=0x0A00)
  target_link_libraries(wintkaa_shell_discovery PUBLIC nlohmann_json::nlohmann_json PRIVATE user32 wtsapi32)
  list(APPEND core_targets wintkaa_shell_discovery)

  target_sources(WinTkaa.Core PRIVATE ipc/PipeServer.cpp shell/TaskbarInspection.cpp shell/ExplorerRuntime.cpp
    shell/WindowsTaskbarAdapter.cpp shell/XamlDiagnosticExports.cpp)
  target_link_libraries(WinTkaa.Core PRIVATE advapi32 bcrypt ole32 oleaut32 shell32 version wintkaa_shell_discovery)
endif()

foreach(target IN LISTS core_targets)
  set_target_properties(${target} PROPERTIES
    CXX_STANDARD 23
    CXX_STANDARD_REQUIRED ON
    CXX_EXTENSIONS OFF
  )
  if(MSVC)
    target_compile_options(${target} PRIVATE /W4 /WX /permissive- /utf-8)
  else()
    target_compile_options(${target} PRIVATE -Wall -Wextra -Wpedantic -Werror)
  endif()
endforeach()
