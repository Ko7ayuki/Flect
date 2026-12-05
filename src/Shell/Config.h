#pragma once

#include <utility>

#include "framework.h"

struct RoutineEntry {
  std::wstring id;
  std::wstring name;
  std::wstring kind;
  std::set<std::wstring> extensions;
  bool manual = false;
};

struct ShellConfig {
  std::wstring language;
  std::set<std::wstring> hidden;
  std::vector<std::pair<std::wstring, std::wstring>> presets;
  std::vector<RoutineEntry> routines;
};

namespace Config {

ShellConfig Get();

}
