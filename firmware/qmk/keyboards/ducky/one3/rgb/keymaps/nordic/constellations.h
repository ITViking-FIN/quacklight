// Copyright 2026 the QuackLight authors
// SPDX-License-Identifier: GPL-2.0-or-later
//
// Constellations for the "twinkle stars" effect, on the full-size One 3. The shapes come from the stars' real
// positions, stretched sideways and turned to fit the keys (Orion placed by hand, without its faint head).
#pragma once

typedef struct {
    uint8_t led;
    uint8_t light; // brighter stars get brighter keys
    uint8_t tint;  // index into star_tints
} star_t;

enum { STAR_WHITE, STAR_BLUE, STAR_YELLOW, STAR_ORANGE, STAR_RED };

// as LEDs need them: more strongly coloured than on a screen
static const uint8_t star_tints[][3] = {
    [STAR_WHITE]  = {255, 244, 223},
    [STAR_BLUE]   = {98, 141, 255},
    [STAR_YELLOW] = {255, 207, 111},
    [STAR_ORANGE] = {255, 111, 29},
    [STAR_RED]    = {255, 40, 10},
};

#define CONSTELLATION_STARS_MAX 9

typedef struct {
    uint8_t count;
    star_t  stars[CONSTELLATION_STARS_MAX];
} constellation_t;

static const constellation_t constellations[] = {
    { // Orion
        7,
        {
            {4, 255, STAR_RED}, // Betelgeuse: key F4
            {9, 194, STAR_BLUE}, // Bellatrix: key F9
            {50, 164, STAR_BLUE}, // Mintaka: key O
            {49, 192, STAR_BLUE}, // Alnilam: key I
            {48, 187, STAR_BLUE}, // Alnitak: key U
            {85, 173, STAR_BLUE}, // Saiph: key B
            {90, 255, STAR_BLUE}, // Rigel: key -
        },
    },
    { // Big Dipper
        7,
        {
            {16, 186, STAR_YELLOW}, // Dubhe: key Calc
            {93, 157, STAR_WHITE}, // Merak: key 1
            {107, 154, STAR_WHITE}, // Phecda: key Fn
            {52, 114, STAR_WHITE}, // Megrez: key Å
            {28, 187, STAR_WHITE}, // Alioth: key 8
            {4, 162, STAR_WHITE}, // Mizar: key F4
            {41, 183, STAR_BLUE}, // Alkaid: key Tab
        },
    },
    { // Cassiopeia
        5,
        {
            {20, 111, STAR_BLUE}, // Segin: key §
            {85, 142, STAR_WHITE}, // Ruchbah: key B
            {51, 152, STAR_BLUE}, // Gamma: key P
            {110, 164, STAR_ORANGE}, // Schedar: key ↓
            {17, 162, STAR_WHITE}, // Caph: key Mute
        },
    },
    { // Cygnus
        6,
        {
            {21, 215, STAR_WHITE}, // Deneb: key 1
            {44, 166, STAR_YELLOW}, // Sadr: key E
            {99, 153, STAR_ORANGE}, // Gienah: key Alt
            {4, 133, STAR_BLUE}, // Fawaris: key F4
            {68, 89, STAR_ORANGE}, // Eta: key H
            {89, 123, STAR_ORANGE}, // Albireo: key .
        },
    },
    { // Leo
        9,
        {
            {107, 210, STAR_BLUE}, // Regulus: key Fn
            {74, 105, STAR_WHITE}, // Eta: key '
            {52, 176, STAR_ORANGE}, // Algieba: key Å
            {32, 110, STAR_WHITE}, // Adhafera: key ´
            {13, 90, STAR_ORANGE}, // Rasalas: key PrtSc
            {35, 128, STAR_YELLOW}, // Epsilon: key Home
            {25, 148, STAR_WHITE}, // Zosma: key 5
            {66, 113, STAR_WHITE}, // Chertan: key F
            {41, 169, STAR_WHITE}, // Denebola: key Tab
        },
    },
    { // Gemini
        9,
        {
            {3, 197, STAR_WHITE}, // Castor: key F3
            {44, 221, STAR_ORANGE}, // Pollux: key E
            {87, 104, STAR_WHITE}, // Wasat: key M
            {89, 85, STAR_YELLOW}, // Mekbuda: key .
            {109, 179, STAR_WHITE}, // Alhena: key ←
            {6, 77, STAR_ORANGE}, // Tau: key F6
            {32, 125, STAR_YELLOW}, // Mebsuta: key ´
            {34, 133, STAR_RED}, // Tejat: key Ins
            {35, 114, STAR_RED}, // Propus: key Home
        },
    },
    { // Lyra
        5,
        {
            {77, 255, STAR_BLUE}, // Vega: key 5
            {56, 77, STAR_WHITE}, // Zeta: key End
            {11, 77, STAR_RED}, // Delta: key F11
            {25, 116, STAR_BLUE}, // Sulafat: key 5
            {69, 105, STAR_WHITE}, // Sheliak: key J
        },
    },
    { // Taurus
        7,
        {
            {88, 237, STAR_ORANGE}, // Aldebaran: key ,
            {71, 105, STAR_ORANGE}, // Ain: key L
            {90, 99, STAR_YELLOW}, // Gamma: key -
            {108, 110, STAR_BLUE}, // Lambda: key Ctrl
            {63, 128, STAR_BLUE}, // Zeta: key A
            {2, 194, STAR_BLUE}, // Elnath: key F2
            {12, 133, STAR_BLUE}, // Alcyone (Pleiades): key F12
        },
    },
};

#define CONSTELLATION_COUNT (sizeof(constellations) / sizeof(constellations[0]))
