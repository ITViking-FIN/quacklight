// Copyright 2026 ITViking-FIN
// SPDX-License-Identifier: GPL-2.0-or-later
//
// Extra lighting effects for this keymap. They are numbered after QMK's built-in effects.

RGB_MATRIX_EFFECT(PINWHEEL_BLADES)
RGB_MATRIX_EFFECT(BAND_VAL_REVERSE)
RGB_MATRIX_EFFECT(CYCLE_RIGHT_LEFT)
RGB_MATRIX_EFFECT(SCANNER)
RGB_MATRIX_EFFECT(PER_KEY)

#ifdef RGB_MATRIX_CUSTOM_EFFECT_IMPLS

// QMK's "rainbow pinwheels" colours, with three dark blades on each of the two wheels so the
// rotation is easy to see. The blades turn together with the colours.
static bool PINWHEEL_BLADES(effect_params_t* params) {
    RGB_MATRIX_USE_LIMITS(led_min, led_max);

    uint16_t time      = scale16by8(g_rgb_timer, qadd8(rgb_matrix_config.speed / 4, 1)); // never 0: the effect would stand still
    int8_t   cos_value = cos8(time) - 128;
    int8_t   sin_value = sin8(time) - 128;

    for (uint8_t i = led_min; i < led_max; i++) {
        RGB_MATRIX_TEST_LED_FLAGS();
        // position relative to the centre of the nearer wheel; the right wheel mirrors the left
        int16_t dx = 56 - abs8(g_led_config.point[i].x - k_rgb_matrix_center.x);
        int16_t dy = g_led_config.point[i].y - k_rgb_matrix_center.y;

        hsv_t hsv = rgb_matrix_config.hsv;
        hsv.h += (dy * 3 * sin_value + dx * 3 * cos_value) / 128;

        uint8_t blade = sin8((uint8_t)((atan2_8(dy, dx) - (uint8_t)time) * 3));
        if (blade < 96) {
            hsv.v = scale8(hsv.v, blade * 8 / 3); // fades to black in the middle of a blade
        }

        rgb_t rgb = rgb_matrix_hsv_to_rgb(hsv);
        rgb_matrix_set_color(i, rgb.r, rgb.g, rgb.b);
    }
    return rgb_matrix_check_finished_leds(led_max);
}

// QMK's "band val" (a bar of the chosen colour sweeping left to right), going right to left.
static hsv_t BAND_VAL_REVERSE_math(hsv_t hsv, uint8_t i, uint8_t time) {
    int16_t v = hsv.v - abs(scale8(g_led_config.point[i].x, 228) + 28 - (uint8_t)(255 - time)) * 8;
    hsv.v     = scale8(v < 0 ? 0 : v, hsv.v);
    return hsv;
}

static bool BAND_VAL_REVERSE(effect_params_t* params) {
    return effect_runner_i(params, &BAND_VAL_REVERSE_math);
}

// QMK's "cycle left right" (rainbow wave), going right to left.
static hsv_t CYCLE_RIGHT_LEFT_math(hsv_t hsv, uint8_t i, uint8_t time) {
    hsv.h = g_led_config.point[i].x + time;
    return hsv;
}

static bool CYCLE_RIGHT_LEFT(effect_params_t* params) {
    return effect_runner_i(params, &CYCLE_RIGHT_LEFT_math);
}

// A bar of the chosen colour bouncing between the right and left edge. Each column lights fully when
// the bar passes and then fades with time. Settings (keymap.c):
//   scanner_tail    how long the tail is: at 255, when the bar reaches the far edge, the edge it started
//                   from is down to about 8 %.
//   scanner_return  speed of the right-to-left pass (towards Esc), in percent of the left-to-right pass.
// One full there-and-back always takes 256 time steps; the two passes share them out.
extern uint8_t scanner_tail;
extern uint8_t scanner_return;

static int16_t scanner_fade(uint8_t age, uint16_t pass_time) {
    uint16_t fade_time = (pass_time * scanner_tail) / 255 + 1; // age at which a column is down to 8 %
    return 255 - (int16_t)(((uint16_t)age * 235) / fade_time);
}

static hsv_t SCANNER_math(hsv_t hsv, uint8_t i, uint8_t time) {
    uint16_t slow = (256u * scanner_return) / (100u + scanner_return); // duration of the left-to-right pass
    uint16_t fast = 256 - slow;                                        // duration of the right-to-left pass
    uint16_t x    = g_led_config.point[i].x > 224 ? 224 : g_led_config.point[i].x;
    x             = 224 - x;                                           // measure from the right edge

    // the cycle starts at the right edge: right to left during [0, fast), left to right during [fast, 256)
    uint8_t passed_left  = (x * fast) / 224;
    uint8_t passed_right = fast + ((224 - x) * slow) / 224;

    int16_t a = scanner_fade(time - passed_left, fast);
    int16_t b = scanner_fade(time - passed_right, slow);
    int16_t v = a > b ? a : b;
    hsv.v     = scale8(hsv.v, v < 0 ? 0 : v);
    return hsv;
}

static bool SCANNER(effect_params_t* params) {
    return effect_runner_i(params, &SCANNER_math);
}

// Every LED in its own colour, as painted from the PC (per_key_color in keymap.c). The brightness
// setting scales all of them.
extern uint8_t (*const per_key_color)[3];

static bool PER_KEY(effect_params_t* params) {
    RGB_MATRIX_USE_LIMITS(led_min, led_max);
    uint8_t v = rgb_matrix_config.hsv.v;
    for (uint8_t i = led_min; i < led_max; i++) {
        RGB_MATRIX_TEST_LED_FLAGS();
        rgb_matrix_set_color(i, scale8(per_key_color[i][0], v), scale8(per_key_color[i][1], v), scale8(per_key_color[i][2], v));
    }
    return rgb_matrix_check_finished_leds(led_max);
}

#endif // RGB_MATRIX_CUSTOM_EFFECT_IMPLS
