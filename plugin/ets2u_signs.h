#pragma once
// Model signs: see ets2u_signs.cpp.
#include "scssdk.h"

void signs_init(scs_log_t log);  // from scs_telemetry_init
void signs_frame();              // from the frame_end event
void signs_shutdown();           // from scs_telemetry_shutdown
