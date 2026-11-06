export interface District {
  code: string
  name: string
  provinceCode: string
}

export interface Province {
  code: string
  name: string
  isMajor?: boolean
  districts: District[]
}

// Danh mục chuẩn 34 Tỉnh / Thành phố mới (Nghị quyết số 202/2025/QH15) và 696 Quận / Huyện
export const administrativeData: Province[] = [
  {
    "code": "01",
    "name": "Thành phố Hà Nội",
    "isMajor": true,
    "districts": [
      {
        "code": "001",
        "name": "Quận Ba Đình",
        "provinceCode": "01"
      },
      {
        "code": "002",
        "name": "Quận Hoàn Kiếm",
        "provinceCode": "01"
      },
      {
        "code": "003",
        "name": "Quận Tây Hồ",
        "provinceCode": "01"
      },
      {
        "code": "004",
        "name": "Quận Long Biên",
        "provinceCode": "01"
      },
      {
        "code": "005",
        "name": "Quận Cầu Giấy",
        "provinceCode": "01"
      },
      {
        "code": "006",
        "name": "Quận Đống Đa",
        "provinceCode": "01"
      },
      {
        "code": "007",
        "name": "Quận Hai Bà Trưng",
        "provinceCode": "01"
      },
      {
        "code": "008",
        "name": "Quận Hoàng Mai",
        "provinceCode": "01"
      },
      {
        "code": "009",
        "name": "Quận Thanh Xuân",
        "provinceCode": "01"
      },
      {
        "code": "016",
        "name": "Huyện Sóc Sơn",
        "provinceCode": "01"
      },
      {
        "code": "017",
        "name": "Huyện Đông Anh",
        "provinceCode": "01"
      },
      {
        "code": "018",
        "name": "Huyện Gia Lâm",
        "provinceCode": "01"
      },
      {
        "code": "019",
        "name": "Quận Nam Từ Liêm",
        "provinceCode": "01"
      },
      {
        "code": "020",
        "name": "Huyện Thanh Trì",
        "provinceCode": "01"
      },
      {
        "code": "021",
        "name": "Quận Bắc Từ Liêm",
        "provinceCode": "01"
      },
      {
        "code": "250",
        "name": "Huyện Mê Linh",
        "provinceCode": "01"
      },
      {
        "code": "268",
        "name": "Quận Hà Đông",
        "provinceCode": "01"
      },
      {
        "code": "269",
        "name": "Thị xã Sơn Tây",
        "provinceCode": "01"
      },
      {
        "code": "271",
        "name": "Huyện Ba Vì",
        "provinceCode": "01"
      },
      {
        "code": "272",
        "name": "Huyện Phúc Thọ",
        "provinceCode": "01"
      },
      {
        "code": "273",
        "name": "Huyện Đan Phượng",
        "provinceCode": "01"
      },
      {
        "code": "274",
        "name": "Huyện Hoài Đức",
        "provinceCode": "01"
      },
      {
        "code": "275",
        "name": "Huyện Quốc Oai",
        "provinceCode": "01"
      },
      {
        "code": "276",
        "name": "Huyện Thạch Thất",
        "provinceCode": "01"
      },
      {
        "code": "277",
        "name": "Huyện Chương Mỹ",
        "provinceCode": "01"
      },
      {
        "code": "278",
        "name": "Huyện Thanh Oai",
        "provinceCode": "01"
      },
      {
        "code": "279",
        "name": "Huyện Thường Tín",
        "provinceCode": "01"
      },
      {
        "code": "280",
        "name": "Huyện Phú Xuyên",
        "provinceCode": "01"
      },
      {
        "code": "281",
        "name": "Huyện Ứng Hòa",
        "provinceCode": "01"
      },
      {
        "code": "282",
        "name": "Huyện Mỹ Đức",
        "provinceCode": "01"
      }
    ]
  },
  {
    "code": "79",
    "name": "Thành phố Hồ Chí Minh",
    "isMajor": true,
    "districts": [
      {
        "code": "718",
        "name": "Thành phố Thủ Dầu Một",
        "provinceCode": "79"
      },
      {
        "code": "719",
        "name": "Huyện Bàu Bàng",
        "provinceCode": "79"
      },
      {
        "code": "720",
        "name": "Huyện Dầu Tiếng",
        "provinceCode": "79"
      },
      {
        "code": "721",
        "name": "Thành phố Bến Cát",
        "provinceCode": "79"
      },
      {
        "code": "722",
        "name": "Huyện Phú Giáo",
        "provinceCode": "79"
      },
      {
        "code": "723",
        "name": "Thành phố Tân Uyên",
        "provinceCode": "79"
      },
      {
        "code": "724",
        "name": "Thành phố Dĩ An",
        "provinceCode": "79"
      },
      {
        "code": "725",
        "name": "Thành phố Thuận An",
        "provinceCode": "79"
      },
      {
        "code": "726",
        "name": "Huyện Bắc Tân Uyên",
        "provinceCode": "79"
      },
      {
        "code": "747",
        "name": "Thành phố Vũng Tàu",
        "provinceCode": "79"
      },
      {
        "code": "748",
        "name": "Thành phố Bà Rịa",
        "provinceCode": "79"
      },
      {
        "code": "750",
        "name": "Huyện Châu Đức",
        "provinceCode": "79"
      },
      {
        "code": "751",
        "name": "Huyện Xuyên Mộc",
        "provinceCode": "79"
      },
      {
        "code": "753",
        "name": "Huyện Long Đất",
        "provinceCode": "79"
      },
      {
        "code": "754",
        "name": "Thị xã Phú Mỹ",
        "provinceCode": "79"
      },
      {
        "code": "755",
        "name": "Huyện Côn Đảo",
        "provinceCode": "79"
      },
      {
        "code": "760",
        "name": "Quận 1",
        "provinceCode": "79"
      },
      {
        "code": "761",
        "name": "Quận 12",
        "provinceCode": "79"
      },
      {
        "code": "764",
        "name": "Quận Gò Vấp",
        "provinceCode": "79"
      },
      {
        "code": "765",
        "name": "Quận Bình Thạnh",
        "provinceCode": "79"
      },
      {
        "code": "766",
        "name": "Quận Tân Bình",
        "provinceCode": "79"
      },
      {
        "code": "767",
        "name": "Quận Tân Phú",
        "provinceCode": "79"
      },
      {
        "code": "768",
        "name": "Quận Phú Nhuận",
        "provinceCode": "79"
      },
      {
        "code": "769",
        "name": "Thành phố Thủ Đức",
        "provinceCode": "79"
      },
      {
        "code": "770",
        "name": "Quận 3",
        "provinceCode": "79"
      },
      {
        "code": "771",
        "name": "Quận 10",
        "provinceCode": "79"
      },
      {
        "code": "772",
        "name": "Quận 11",
        "provinceCode": "79"
      },
      {
        "code": "773",
        "name": "Quận 4",
        "provinceCode": "79"
      },
      {
        "code": "774",
        "name": "Quận 5",
        "provinceCode": "79"
      },
      {
        "code": "775",
        "name": "Quận 6",
        "provinceCode": "79"
      },
      {
        "code": "776",
        "name": "Quận 8",
        "provinceCode": "79"
      },
      {
        "code": "777",
        "name": "Quận Bình Tân",
        "provinceCode": "79"
      },
      {
        "code": "778",
        "name": "Quận 7",
        "provinceCode": "79"
      },
      {
        "code": "783",
        "name": "Huyện Củ Chi",
        "provinceCode": "79"
      },
      {
        "code": "784",
        "name": "Huyện Hóc Môn",
        "provinceCode": "79"
      },
      {
        "code": "785",
        "name": "Huyện Bình Chánh",
        "provinceCode": "79"
      },
      {
        "code": "786",
        "name": "Huyện Nhà Bè",
        "provinceCode": "79"
      },
      {
        "code": "787",
        "name": "Huyện Cần Giờ",
        "provinceCode": "79"
      }
    ]
  },
  {
    "code": "48",
    "name": "Thành phố Đà Nẵng",
    "isMajor": true,
    "districts": [
      {
        "code": "490",
        "name": "Quận Liên Chiểu",
        "provinceCode": "48"
      },
      {
        "code": "491",
        "name": "Quận Thanh Khê",
        "provinceCode": "48"
      },
      {
        "code": "492",
        "name": "Quận Hải Châu",
        "provinceCode": "48"
      },
      {
        "code": "493",
        "name": "Quận Sơn Trà",
        "provinceCode": "48"
      },
      {
        "code": "494",
        "name": "Quận Ngũ Hành Sơn",
        "provinceCode": "48"
      },
      {
        "code": "495",
        "name": "Quận Cẩm Lệ",
        "provinceCode": "48"
      },
      {
        "code": "497",
        "name": "Huyện Hòa Vang",
        "provinceCode": "48"
      },
      {
        "code": "498",
        "name": "Huyện Hoàng Sa",
        "provinceCode": "48"
      },
      {
        "code": "502",
        "name": "Thành phố Tam Kỳ",
        "provinceCode": "48"
      },
      {
        "code": "503",
        "name": "Thành phố Hội An",
        "provinceCode": "48"
      },
      {
        "code": "504",
        "name": "Huyện Tây Giang",
        "provinceCode": "48"
      },
      {
        "code": "505",
        "name": "Huyện Đông Giang",
        "provinceCode": "48"
      },
      {
        "code": "506",
        "name": "Huyện Đại Lộc",
        "provinceCode": "48"
      },
      {
        "code": "507",
        "name": "Thị xã Điện Bàn",
        "provinceCode": "48"
      },
      {
        "code": "508",
        "name": "Huyện Duy Xuyên",
        "provinceCode": "48"
      },
      {
        "code": "509",
        "name": "Huyện Quế Sơn",
        "provinceCode": "48"
      },
      {
        "code": "510",
        "name": "Huyện Nam Giang",
        "provinceCode": "48"
      },
      {
        "code": "511",
        "name": "Huyện Phước Sơn",
        "provinceCode": "48"
      },
      {
        "code": "512",
        "name": "Huyện Hiệp Đức",
        "provinceCode": "48"
      },
      {
        "code": "513",
        "name": "Huyện Thăng Bình",
        "provinceCode": "48"
      },
      {
        "code": "514",
        "name": "Huyện Tiên Phước",
        "provinceCode": "48"
      },
      {
        "code": "515",
        "name": "Huyện Bắc Trà My",
        "provinceCode": "48"
      },
      {
        "code": "516",
        "name": "Huyện Nam Trà My",
        "provinceCode": "48"
      },
      {
        "code": "517",
        "name": "Huyện Núi Thành",
        "provinceCode": "48"
      },
      {
        "code": "518",
        "name": "Huyện Phú Ninh",
        "provinceCode": "48"
      }
    ]
  },
  {
    "code": "31",
    "name": "Thành phố Hải Phòng",
    "isMajor": true,
    "districts": [
      {
        "code": "288",
        "name": "Thành phố Hải Dương",
        "provinceCode": "31"
      },
      {
        "code": "290",
        "name": "Thành phố Chí Linh",
        "provinceCode": "31"
      },
      {
        "code": "291",
        "name": "Huyện Nam Sách",
        "provinceCode": "31"
      },
      {
        "code": "292",
        "name": "Thị xã Kinh Môn",
        "provinceCode": "31"
      },
      {
        "code": "293",
        "name": "Huyện Kim Thành",
        "provinceCode": "31"
      },
      {
        "code": "294",
        "name": "Huyện Thanh Hà",
        "provinceCode": "31"
      },
      {
        "code": "295",
        "name": "Huyện Cẩm Giàng",
        "provinceCode": "31"
      },
      {
        "code": "296",
        "name": "Huyện Bình Giang",
        "provinceCode": "31"
      },
      {
        "code": "297",
        "name": "Huyện Gia Lộc",
        "provinceCode": "31"
      },
      {
        "code": "298",
        "name": "Huyện Tứ Kỳ",
        "provinceCode": "31"
      },
      {
        "code": "299",
        "name": "Huyện Ninh Giang",
        "provinceCode": "31"
      },
      {
        "code": "300",
        "name": "Huyện Thanh Miện",
        "provinceCode": "31"
      },
      {
        "code": "303",
        "name": "Quận Hồng Bàng",
        "provinceCode": "31"
      },
      {
        "code": "304",
        "name": "Quận Ngô Quyền",
        "provinceCode": "31"
      },
      {
        "code": "305",
        "name": "Quận Lê Chân",
        "provinceCode": "31"
      },
      {
        "code": "306",
        "name": "Quận Hải An",
        "provinceCode": "31"
      },
      {
        "code": "307",
        "name": "Quận Kiến An",
        "provinceCode": "31"
      },
      {
        "code": "308",
        "name": "Quận Đồ Sơn",
        "provinceCode": "31"
      },
      {
        "code": "309",
        "name": "Quận Dương Kinh",
        "provinceCode": "31"
      },
      {
        "code": "311",
        "name": "Thành phố Thuỷ Nguyên",
        "provinceCode": "31"
      },
      {
        "code": "312",
        "name": "Quận An Dương",
        "provinceCode": "31"
      },
      {
        "code": "313",
        "name": "Huyện An Lão",
        "provinceCode": "31"
      },
      {
        "code": "314",
        "name": "Huyện Kiến Thuỵ",
        "provinceCode": "31"
      },
      {
        "code": "315",
        "name": "Huyện Tiên Lãng",
        "provinceCode": "31"
      },
      {
        "code": "316",
        "name": "Huyện Vĩnh Bảo",
        "provinceCode": "31"
      },
      {
        "code": "317",
        "name": "Huyện Cát Hải",
        "provinceCode": "31"
      },
      {
        "code": "318",
        "name": "Huyện Bạch Long Vĩ",
        "provinceCode": "31"
      }
    ]
  },
  {
    "code": "92",
    "name": "Thành phố Cần Thơ",
    "isMajor": true,
    "districts": [
      {
        "code": "916",
        "name": "Quận Ninh Kiều",
        "provinceCode": "92"
      },
      {
        "code": "917",
        "name": "Quận Ô Môn",
        "provinceCode": "92"
      },
      {
        "code": "918",
        "name": "Quận Bình Thuỷ",
        "provinceCode": "92"
      },
      {
        "code": "919",
        "name": "Quận Cái Răng",
        "provinceCode": "92"
      },
      {
        "code": "923",
        "name": "Quận Thốt Nốt",
        "provinceCode": "92"
      },
      {
        "code": "924",
        "name": "Huyện Vĩnh Thạnh",
        "provinceCode": "92"
      },
      {
        "code": "925",
        "name": "Huyện Cờ Đỏ",
        "provinceCode": "92"
      },
      {
        "code": "926",
        "name": "Huyện Phong Điền",
        "provinceCode": "92"
      },
      {
        "code": "927",
        "name": "Huyện Thới Lai",
        "provinceCode": "92"
      },
      {
        "code": "930",
        "name": "Thành phố Vị Thanh",
        "provinceCode": "92"
      },
      {
        "code": "931",
        "name": "Thành phố Ngã Bảy",
        "provinceCode": "92"
      },
      {
        "code": "932",
        "name": "Huyện Châu Thành A",
        "provinceCode": "92"
      },
      {
        "code": "933",
        "name": "Huyện Châu Thành",
        "provinceCode": "92"
      },
      {
        "code": "934",
        "name": "Huyện Phụng Hiệp",
        "provinceCode": "92"
      },
      {
        "code": "935",
        "name": "Huyện Vị Thuỷ",
        "provinceCode": "92"
      },
      {
        "code": "936",
        "name": "Huyện Long Mỹ",
        "provinceCode": "92"
      },
      {
        "code": "937",
        "name": "Thị xã Long Mỹ",
        "provinceCode": "92"
      },
      {
        "code": "941",
        "name": "Thành phố Sóc Trăng",
        "provinceCode": "92"
      },
      {
        "code": "942",
        "name": "Huyện Châu Thành",
        "provinceCode": "92"
      },
      {
        "code": "943",
        "name": "Huyện Kế Sách",
        "provinceCode": "92"
      },
      {
        "code": "944",
        "name": "Huyện Mỹ Tú",
        "provinceCode": "92"
      },
      {
        "code": "945",
        "name": "Huyện Cù Lao Dung",
        "provinceCode": "92"
      },
      {
        "code": "946",
        "name": "Huyện Long Phú",
        "provinceCode": "92"
      },
      {
        "code": "947",
        "name": "Huyện Mỹ Xuyên",
        "provinceCode": "92"
      },
      {
        "code": "948",
        "name": "Thị xã Ngã Năm",
        "provinceCode": "92"
      },
      {
        "code": "949",
        "name": "Huyện Thạnh Trị",
        "provinceCode": "92"
      },
      {
        "code": "950",
        "name": "Thị xã Vĩnh Châu",
        "provinceCode": "92"
      },
      {
        "code": "951",
        "name": "Huyện Trần Đề",
        "provinceCode": "92"
      }
    ]
  },
  {
    "code": "46",
    "name": "Thành phố Huế",
    "isMajor": true,
    "districts": [
      {
        "code": "474",
        "name": "Quận Thuận Hóa",
        "provinceCode": "46"
      },
      {
        "code": "475",
        "name": "Quận Phú Xuân",
        "provinceCode": "46"
      },
      {
        "code": "476",
        "name": "Thị xã Phong Điền",
        "provinceCode": "46"
      },
      {
        "code": "477",
        "name": "Huyện Quảng Điền",
        "provinceCode": "46"
      },
      {
        "code": "478",
        "name": "Huyện Phú Vang",
        "provinceCode": "46"
      },
      {
        "code": "479",
        "name": "Thị xã Hương Thủy",
        "provinceCode": "46"
      },
      {
        "code": "480",
        "name": "Thị xã Hương Trà",
        "provinceCode": "46"
      },
      {
        "code": "481",
        "name": "Huyện A Lưới",
        "provinceCode": "46"
      },
      {
        "code": "482",
        "name": "Huyện Phú Lộc",
        "provinceCode": "46"
      }
    ]
  },
  {
    "code": "89",
    "name": "Tỉnh An Giang",
    "isMajor": false,
    "districts": [
      {
        "code": "883",
        "name": "Thành phố Long Xuyên",
        "provinceCode": "89"
      },
      {
        "code": "884",
        "name": "Thành phố Châu Đốc",
        "provinceCode": "89"
      },
      {
        "code": "886",
        "name": "Huyện An Phú",
        "provinceCode": "89"
      },
      {
        "code": "887",
        "name": "Thị xã Tân Châu",
        "provinceCode": "89"
      },
      {
        "code": "888",
        "name": "Huyện Phú Tân",
        "provinceCode": "89"
      },
      {
        "code": "889",
        "name": "Huyện Châu Phú",
        "provinceCode": "89"
      },
      {
        "code": "890",
        "name": "Thị xã Tịnh Biên",
        "provinceCode": "89"
      },
      {
        "code": "891",
        "name": "Huyện Tri Tôn",
        "provinceCode": "89"
      },
      {
        "code": "892",
        "name": "Huyện Châu Thành",
        "provinceCode": "89"
      },
      {
        "code": "893",
        "name": "Huyện Chợ Mới",
        "provinceCode": "89"
      },
      {
        "code": "894",
        "name": "Huyện Thoại Sơn",
        "provinceCode": "89"
      },
      {
        "code": "899",
        "name": "Thành phố Rạch Giá",
        "provinceCode": "89"
      },
      {
        "code": "900",
        "name": "Thành phố Hà Tiên",
        "provinceCode": "89"
      },
      {
        "code": "902",
        "name": "Huyện Kiên Lương",
        "provinceCode": "89"
      },
      {
        "code": "903",
        "name": "Huyện Hòn Đất",
        "provinceCode": "89"
      },
      {
        "code": "904",
        "name": "Huyện Tân Hiệp",
        "provinceCode": "89"
      },
      {
        "code": "905",
        "name": "Huyện Châu Thành",
        "provinceCode": "89"
      },
      {
        "code": "906",
        "name": "Huyện Giồng Riềng",
        "provinceCode": "89"
      },
      {
        "code": "907",
        "name": "Huyện Gò Quao",
        "provinceCode": "89"
      },
      {
        "code": "908",
        "name": "Huyện An Biên",
        "provinceCode": "89"
      },
      {
        "code": "909",
        "name": "Huyện An Minh",
        "provinceCode": "89"
      },
      {
        "code": "910",
        "name": "Huyện Vĩnh Thuận",
        "provinceCode": "89"
      },
      {
        "code": "911",
        "name": "Thành phố Phú Quốc",
        "provinceCode": "89"
      },
      {
        "code": "912",
        "name": "Huyện Kiên Hải",
        "provinceCode": "89"
      },
      {
        "code": "913",
        "name": "Huyện U Minh Thượng",
        "provinceCode": "89"
      },
      {
        "code": "914",
        "name": "Huyện Giang Thành",
        "provinceCode": "89"
      }
    ]
  },
  {
    "code": "27",
    "name": "Tỉnh Bắc Ninh",
    "isMajor": false,
    "districts": [
      {
        "code": "213",
        "name": "Thành phố Bắc Giang",
        "provinceCode": "27"
      },
      {
        "code": "215",
        "name": "Huyện Yên Thế",
        "provinceCode": "27"
      },
      {
        "code": "216",
        "name": "Huyện Tân Yên",
        "provinceCode": "27"
      },
      {
        "code": "217",
        "name": "Huyện Lạng Giang",
        "provinceCode": "27"
      },
      {
        "code": "218",
        "name": "Huyện Lục Nam",
        "provinceCode": "27"
      },
      {
        "code": "219",
        "name": "Huyện Lục Ngạn",
        "provinceCode": "27"
      },
      {
        "code": "220",
        "name": "Huyện Sơn Động",
        "provinceCode": "27"
      },
      {
        "code": "222",
        "name": "Thị xã Việt Yên",
        "provinceCode": "27"
      },
      {
        "code": "223",
        "name": "Huyện Hiệp Hòa",
        "provinceCode": "27"
      },
      {
        "code": "224",
        "name": "Thị xã Chũ",
        "provinceCode": "27"
      },
      {
        "code": "256",
        "name": "Thành phố Bắc Ninh",
        "provinceCode": "27"
      },
      {
        "code": "258",
        "name": "Huyện Yên Phong",
        "provinceCode": "27"
      },
      {
        "code": "259",
        "name": "Thị xã Quế Võ",
        "provinceCode": "27"
      },
      {
        "code": "260",
        "name": "Huyện Tiên Du",
        "provinceCode": "27"
      },
      {
        "code": "261",
        "name": "Thành phố Từ Sơn",
        "provinceCode": "27"
      },
      {
        "code": "262",
        "name": "Thị xã Thuận Thành",
        "provinceCode": "27"
      },
      {
        "code": "263",
        "name": "Huyện Gia Bình",
        "provinceCode": "27"
      },
      {
        "code": "264",
        "name": "Huyện Lương Tài",
        "provinceCode": "27"
      }
    ]
  },
  {
    "code": "96",
    "name": "Tỉnh Cà Mau",
    "isMajor": false,
    "districts": [
      {
        "code": "954",
        "name": "Thành phố Bạc Liêu",
        "provinceCode": "96"
      },
      {
        "code": "956",
        "name": "Huyện Hồng Dân",
        "provinceCode": "96"
      },
      {
        "code": "957",
        "name": "Huyện Phước Long",
        "provinceCode": "96"
      },
      {
        "code": "958",
        "name": "Huyện Vĩnh Lợi",
        "provinceCode": "96"
      },
      {
        "code": "959",
        "name": "Thị xã Giá Rai",
        "provinceCode": "96"
      },
      {
        "code": "960",
        "name": "Huyện Đông Hải",
        "provinceCode": "96"
      },
      {
        "code": "961",
        "name": "Huyện Hoà Bình",
        "provinceCode": "96"
      },
      {
        "code": "964",
        "name": "Thành phố Cà Mau",
        "provinceCode": "96"
      },
      {
        "code": "966",
        "name": "Huyện U Minh",
        "provinceCode": "96"
      },
      {
        "code": "967",
        "name": "Huyện Thới Bình",
        "provinceCode": "96"
      },
      {
        "code": "968",
        "name": "Huyện Trần Văn Thời",
        "provinceCode": "96"
      },
      {
        "code": "969",
        "name": "Huyện Cái Nước",
        "provinceCode": "96"
      },
      {
        "code": "970",
        "name": "Huyện Đầm Dơi",
        "provinceCode": "96"
      },
      {
        "code": "971",
        "name": "Huyện Năm Căn",
        "provinceCode": "96"
      },
      {
        "code": "972",
        "name": "Huyện Phú Tân",
        "provinceCode": "96"
      },
      {
        "code": "973",
        "name": "Huyện Ngọc Hiển",
        "provinceCode": "96"
      }
    ]
  },
  {
    "code": "04",
    "name": "Tỉnh Cao Bằng",
    "isMajor": false,
    "districts": [
      {
        "code": "040",
        "name": "Thành phố Cao Bằng",
        "provinceCode": "04"
      },
      {
        "code": "042",
        "name": "Huyện Bảo Lâm",
        "provinceCode": "04"
      },
      {
        "code": "043",
        "name": "Huyện Bảo Lạc",
        "provinceCode": "04"
      },
      {
        "code": "045",
        "name": "Huyện Hà Quảng",
        "provinceCode": "04"
      },
      {
        "code": "047",
        "name": "Huyện Trùng Khánh",
        "provinceCode": "04"
      },
      {
        "code": "048",
        "name": "Huyện Hạ Lang",
        "provinceCode": "04"
      },
      {
        "code": "049",
        "name": "Huyện Quảng Hòa",
        "provinceCode": "04"
      },
      {
        "code": "051",
        "name": "Huyện Hoà An",
        "provinceCode": "04"
      },
      {
        "code": "052",
        "name": "Huyện Nguyên Bình",
        "provinceCode": "04"
      },
      {
        "code": "053",
        "name": "Huyện Thạch An",
        "provinceCode": "04"
      }
    ]
  },
  {
    "code": "66",
    "name": "Tỉnh Đắk Lắk",
    "isMajor": false,
    "districts": [
      {
        "code": "555",
        "name": "Thành phố Tuy Hoà",
        "provinceCode": "66"
      },
      {
        "code": "557",
        "name": "Thị xã Sông Cầu",
        "provinceCode": "66"
      },
      {
        "code": "558",
        "name": "Huyện Đồng Xuân",
        "provinceCode": "66"
      },
      {
        "code": "559",
        "name": "Huyện Tuy An",
        "provinceCode": "66"
      },
      {
        "code": "560",
        "name": "Huyện Sơn Hòa",
        "provinceCode": "66"
      },
      {
        "code": "561",
        "name": "Huyện Sông Hinh",
        "provinceCode": "66"
      },
      {
        "code": "562",
        "name": "Huyện Tây Hoà",
        "provinceCode": "66"
      },
      {
        "code": "563",
        "name": "Huyện Phú Hoà",
        "provinceCode": "66"
      },
      {
        "code": "564",
        "name": "Thị xã Đông Hòa",
        "provinceCode": "66"
      },
      {
        "code": "643",
        "name": "Thành phố Buôn Ma Thuột",
        "provinceCode": "66"
      },
      {
        "code": "644",
        "name": "Thị xã Buôn Hồ",
        "provinceCode": "66"
      },
      {
        "code": "645",
        "name": "Huyện Ea H'leo",
        "provinceCode": "66"
      },
      {
        "code": "646",
        "name": "Huyện Ea Súp",
        "provinceCode": "66"
      },
      {
        "code": "647",
        "name": "Huyện Buôn Đôn",
        "provinceCode": "66"
      },
      {
        "code": "648",
        "name": "Huyện Cư M'gar",
        "provinceCode": "66"
      },
      {
        "code": "649",
        "name": "Huyện Krông Búk",
        "provinceCode": "66"
      },
      {
        "code": "650",
        "name": "Huyện Krông Năng",
        "provinceCode": "66"
      },
      {
        "code": "651",
        "name": "Huyện Ea Kar",
        "provinceCode": "66"
      },
      {
        "code": "652",
        "name": "Huyện M'Đrắk",
        "provinceCode": "66"
      },
      {
        "code": "653",
        "name": "Huyện Krông Bông",
        "provinceCode": "66"
      },
      {
        "code": "654",
        "name": "Huyện Krông Pắc",
        "provinceCode": "66"
      },
      {
        "code": "655",
        "name": "Huyện Krông A Na",
        "provinceCode": "66"
      },
      {
        "code": "656",
        "name": "Huyện Lắk",
        "provinceCode": "66"
      },
      {
        "code": "657",
        "name": "Huyện Cư Kuin",
        "provinceCode": "66"
      }
    ]
  },
  {
    "code": "11",
    "name": "Tỉnh Điện Biên",
    "isMajor": false,
    "districts": [
      {
        "code": "094",
        "name": "Thành phố Điện Biên Phủ",
        "provinceCode": "11"
      },
      {
        "code": "095",
        "name": "Thị xã Mường Lay",
        "provinceCode": "11"
      },
      {
        "code": "096",
        "name": "Huyện Mường Nhé",
        "provinceCode": "11"
      },
      {
        "code": "097",
        "name": "Huyện Mường Chà",
        "provinceCode": "11"
      },
      {
        "code": "098",
        "name": "Huyện Tủa Chùa",
        "provinceCode": "11"
      },
      {
        "code": "099",
        "name": "Huyện Tuần Giáo",
        "provinceCode": "11"
      },
      {
        "code": "100",
        "name": "Huyện Điện Biên",
        "provinceCode": "11"
      },
      {
        "code": "101",
        "name": "Huyện Điện Biên Đông",
        "provinceCode": "11"
      },
      {
        "code": "102",
        "name": "Huyện Mường Ảng",
        "provinceCode": "11"
      },
      {
        "code": "103",
        "name": "Huyện Nậm Pồ",
        "provinceCode": "11"
      }
    ]
  },
  {
    "code": "75",
    "name": "Tỉnh Đồng Nai",
    "isMajor": false,
    "districts": [
      {
        "code": "688",
        "name": "Thị xã Phước Long",
        "provinceCode": "75"
      },
      {
        "code": "689",
        "name": "Thành phố Đồng Xoài",
        "provinceCode": "75"
      },
      {
        "code": "690",
        "name": "Thị xã Bình Long",
        "provinceCode": "75"
      },
      {
        "code": "691",
        "name": "Huyện Bù Gia Mập",
        "provinceCode": "75"
      },
      {
        "code": "692",
        "name": "Huyện Lộc Ninh",
        "provinceCode": "75"
      },
      {
        "code": "693",
        "name": "Huyện Bù Đốp",
        "provinceCode": "75"
      },
      {
        "code": "694",
        "name": "Huyện Hớn Quản",
        "provinceCode": "75"
      },
      {
        "code": "695",
        "name": "Huyện Đồng Phú",
        "provinceCode": "75"
      },
      {
        "code": "696",
        "name": "Huyện Bù Đăng",
        "provinceCode": "75"
      },
      {
        "code": "697",
        "name": "Thị xã Chơn Thành",
        "provinceCode": "75"
      },
      {
        "code": "698",
        "name": "Huyện Phú Riềng",
        "provinceCode": "75"
      },
      {
        "code": "731",
        "name": "Thành phố Biên Hòa",
        "provinceCode": "75"
      },
      {
        "code": "732",
        "name": "Thành phố Long Khánh",
        "provinceCode": "75"
      },
      {
        "code": "734",
        "name": "Huyện Tân Phú",
        "provinceCode": "75"
      },
      {
        "code": "735",
        "name": "Huyện Vĩnh Cửu",
        "provinceCode": "75"
      },
      {
        "code": "736",
        "name": "Huyện Định Quán",
        "provinceCode": "75"
      },
      {
        "code": "737",
        "name": "Huyện Trảng Bom",
        "provinceCode": "75"
      },
      {
        "code": "738",
        "name": "Huyện Thống Nhất",
        "provinceCode": "75"
      },
      {
        "code": "739",
        "name": "Huyện Cẩm Mỹ",
        "provinceCode": "75"
      },
      {
        "code": "740",
        "name": "Huyện Long Thành",
        "provinceCode": "75"
      },
      {
        "code": "741",
        "name": "Huyện Xuân Lộc",
        "provinceCode": "75"
      },
      {
        "code": "742",
        "name": "Huyện Nhơn Trạch",
        "provinceCode": "75"
      }
    ]
  },
  {
    "code": "87",
    "name": "Tỉnh Đồng Tháp",
    "isMajor": false,
    "districts": [
      {
        "code": "815",
        "name": "Thành phố Mỹ Tho",
        "provinceCode": "87"
      },
      {
        "code": "816",
        "name": "Thành phố Gò Công",
        "provinceCode": "87"
      },
      {
        "code": "817",
        "name": "Thị xã Cai Lậy",
        "provinceCode": "87"
      },
      {
        "code": "818",
        "name": "Huyện Tân Phước",
        "provinceCode": "87"
      },
      {
        "code": "819",
        "name": "Huyện Cái Bè",
        "provinceCode": "87"
      },
      {
        "code": "820",
        "name": "Huyện Cai Lậy",
        "provinceCode": "87"
      },
      {
        "code": "821",
        "name": "Huyện Châu Thành",
        "provinceCode": "87"
      },
      {
        "code": "822",
        "name": "Huyện Chợ Gạo",
        "provinceCode": "87"
      },
      {
        "code": "823",
        "name": "Huyện Gò Công Tây",
        "provinceCode": "87"
      },
      {
        "code": "824",
        "name": "Huyện Gò Công Đông",
        "provinceCode": "87"
      },
      {
        "code": "825",
        "name": "Huyện Tân Phú Đông",
        "provinceCode": "87"
      },
      {
        "code": "866",
        "name": "Thành phố Cao Lãnh",
        "provinceCode": "87"
      },
      {
        "code": "867",
        "name": "Thành phố Sa Đéc",
        "provinceCode": "87"
      },
      {
        "code": "868",
        "name": "Thành phố Hồng Ngự",
        "provinceCode": "87"
      },
      {
        "code": "869",
        "name": "Huyện Tân Hồng",
        "provinceCode": "87"
      },
      {
        "code": "870",
        "name": "Huyện Hồng Ngự",
        "provinceCode": "87"
      },
      {
        "code": "871",
        "name": "Huyện Tam Nông",
        "provinceCode": "87"
      },
      {
        "code": "872",
        "name": "Huyện Tháp Mười",
        "provinceCode": "87"
      },
      {
        "code": "873",
        "name": "Huyện Cao Lãnh",
        "provinceCode": "87"
      },
      {
        "code": "874",
        "name": "Huyện Thanh Bình",
        "provinceCode": "87"
      },
      {
        "code": "875",
        "name": "Huyện Lấp Vò",
        "provinceCode": "87"
      },
      {
        "code": "876",
        "name": "Huyện Lai Vung",
        "provinceCode": "87"
      },
      {
        "code": "877",
        "name": "Huyện Châu Thành",
        "provinceCode": "87"
      }
    ]
  },
  {
    "code": "64",
    "name": "Tỉnh Gia Lai",
    "isMajor": false,
    "districts": [
      {
        "code": "540",
        "name": "Thành phố Quy Nhơn",
        "provinceCode": "64"
      },
      {
        "code": "542",
        "name": "Huyện An Lão",
        "provinceCode": "64"
      },
      {
        "code": "543",
        "name": "Thị xã Hoài Nhơn",
        "provinceCode": "64"
      },
      {
        "code": "544",
        "name": "Huyện Hoài Ân",
        "provinceCode": "64"
      },
      {
        "code": "545",
        "name": "Huyện Phù Mỹ",
        "provinceCode": "64"
      },
      {
        "code": "546",
        "name": "Huyện Vĩnh Thạnh",
        "provinceCode": "64"
      },
      {
        "code": "547",
        "name": "Huyện Tây Sơn",
        "provinceCode": "64"
      },
      {
        "code": "548",
        "name": "Huyện Phù Cát",
        "provinceCode": "64"
      },
      {
        "code": "549",
        "name": "Thị xã An Nhơn",
        "provinceCode": "64"
      },
      {
        "code": "550",
        "name": "Huyện Tuy Phước",
        "provinceCode": "64"
      },
      {
        "code": "551",
        "name": "Huyện Vân Canh",
        "provinceCode": "64"
      },
      {
        "code": "622",
        "name": "Thành phố Pleiku",
        "provinceCode": "64"
      },
      {
        "code": "623",
        "name": "Thị xã An Khê",
        "provinceCode": "64"
      },
      {
        "code": "624",
        "name": "Thị xã Ayun Pa",
        "provinceCode": "64"
      },
      {
        "code": "625",
        "name": "Huyện KBang",
        "provinceCode": "64"
      },
      {
        "code": "626",
        "name": "Huyện Đăk Đoa",
        "provinceCode": "64"
      },
      {
        "code": "627",
        "name": "Huyện Chư Păh",
        "provinceCode": "64"
      },
      {
        "code": "628",
        "name": "Huyện Ia Grai",
        "provinceCode": "64"
      },
      {
        "code": "629",
        "name": "Huyện Mang Yang",
        "provinceCode": "64"
      },
      {
        "code": "630",
        "name": "Huyện Kông Chro",
        "provinceCode": "64"
      },
      {
        "code": "631",
        "name": "Huyện Đức Cơ",
        "provinceCode": "64"
      },
      {
        "code": "632",
        "name": "Huyện Chư Prông",
        "provinceCode": "64"
      },
      {
        "code": "633",
        "name": "Huyện Chư Sê",
        "provinceCode": "64"
      },
      {
        "code": "634",
        "name": "Huyện Đăk Pơ",
        "provinceCode": "64"
      },
      {
        "code": "635",
        "name": "Huyện Ia Pa",
        "provinceCode": "64"
      },
      {
        "code": "637",
        "name": "Huyện Krông Pa",
        "provinceCode": "64"
      },
      {
        "code": "638",
        "name": "Huyện Phú Thiện",
        "provinceCode": "64"
      },
      {
        "code": "639",
        "name": "Huyện Chư Pưh",
        "provinceCode": "64"
      }
    ]
  },
  {
    "code": "42",
    "name": "Tỉnh Hà Tĩnh",
    "isMajor": false,
    "districts": [
      {
        "code": "436",
        "name": "Thành phố Hà Tĩnh",
        "provinceCode": "42"
      },
      {
        "code": "437",
        "name": "Thị xã Hồng Lĩnh",
        "provinceCode": "42"
      },
      {
        "code": "439",
        "name": "Huyện Hương Sơn",
        "provinceCode": "42"
      },
      {
        "code": "440",
        "name": "Huyện Đức Thọ",
        "provinceCode": "42"
      },
      {
        "code": "441",
        "name": "Huyện Vũ Quang",
        "provinceCode": "42"
      },
      {
        "code": "442",
        "name": "Huyện Nghi Xuân",
        "provinceCode": "42"
      },
      {
        "code": "443",
        "name": "Huyện Can Lộc",
        "provinceCode": "42"
      },
      {
        "code": "444",
        "name": "Huyện Hương Khê",
        "provinceCode": "42"
      },
      {
        "code": "445",
        "name": "Huyện Thạch Hà",
        "provinceCode": "42"
      },
      {
        "code": "446",
        "name": "Huyện Cẩm Xuyên",
        "provinceCode": "42"
      },
      {
        "code": "447",
        "name": "Huyện Kỳ Anh",
        "provinceCode": "42"
      },
      {
        "code": "449",
        "name": "Thị xã Kỳ Anh",
        "provinceCode": "42"
      }
    ]
  },
  {
    "code": "33",
    "name": "Tỉnh Hưng Yên",
    "isMajor": false,
    "districts": [
      {
        "code": "323",
        "name": "Thành phố Hưng Yên",
        "provinceCode": "33"
      },
      {
        "code": "325",
        "name": "Huyện Văn Lâm",
        "provinceCode": "33"
      },
      {
        "code": "326",
        "name": "Huyện Văn Giang",
        "provinceCode": "33"
      },
      {
        "code": "327",
        "name": "Huyện Yên Mỹ",
        "provinceCode": "33"
      },
      {
        "code": "328",
        "name": "Thị xã Mỹ Hào",
        "provinceCode": "33"
      },
      {
        "code": "329",
        "name": "Huyện Ân Thi",
        "provinceCode": "33"
      },
      {
        "code": "330",
        "name": "Huyện Khoái Châu",
        "provinceCode": "33"
      },
      {
        "code": "331",
        "name": "Huyện Kim Động",
        "provinceCode": "33"
      },
      {
        "code": "332",
        "name": "Huyện Tiên Lữ",
        "provinceCode": "33"
      },
      {
        "code": "333",
        "name": "Huyện Phù Cừ",
        "provinceCode": "33"
      },
      {
        "code": "336",
        "name": "Thành phố Thái Bình",
        "provinceCode": "33"
      },
      {
        "code": "338",
        "name": "Huyện Quỳnh Phụ",
        "provinceCode": "33"
      },
      {
        "code": "339",
        "name": "Huyện Hưng Hà",
        "provinceCode": "33"
      },
      {
        "code": "340",
        "name": "Huyện Đông Hưng",
        "provinceCode": "33"
      },
      {
        "code": "341",
        "name": "Huyện Thái Thụy",
        "provinceCode": "33"
      },
      {
        "code": "342",
        "name": "Huyện Tiền Hải",
        "provinceCode": "33"
      },
      {
        "code": "343",
        "name": "Huyện Kiến Xương",
        "provinceCode": "33"
      },
      {
        "code": "344",
        "name": "Huyện Vũ Thư",
        "provinceCode": "33"
      }
    ]
  },
  {
    "code": "56",
    "name": "Tỉnh Khánh Hòa",
    "isMajor": false,
    "districts": [
      {
        "code": "568",
        "name": "Thành phố Nha Trang",
        "provinceCode": "56"
      },
      {
        "code": "569",
        "name": "Thành phố Cam Ranh",
        "provinceCode": "56"
      },
      {
        "code": "570",
        "name": "Huyện Cam Lâm",
        "provinceCode": "56"
      },
      {
        "code": "571",
        "name": "Huyện Vạn Ninh",
        "provinceCode": "56"
      },
      {
        "code": "572",
        "name": "Thị xã Ninh Hòa",
        "provinceCode": "56"
      },
      {
        "code": "573",
        "name": "Huyện Khánh Vĩnh",
        "provinceCode": "56"
      },
      {
        "code": "574",
        "name": "Huyện Diên Khánh",
        "provinceCode": "56"
      },
      {
        "code": "575",
        "name": "Huyện Khánh Sơn",
        "provinceCode": "56"
      },
      {
        "code": "576",
        "name": "Huyện Trường Sa",
        "provinceCode": "56"
      },
      {
        "code": "582",
        "name": "Thành phố Phan Rang - Tháp Chàm",
        "provinceCode": "56"
      },
      {
        "code": "584",
        "name": "Huyện Bác Ái",
        "provinceCode": "56"
      },
      {
        "code": "585",
        "name": "Huyện Ninh Sơn",
        "provinceCode": "56"
      },
      {
        "code": "586",
        "name": "Huyện Ninh Hải",
        "provinceCode": "56"
      },
      {
        "code": "587",
        "name": "Huyện Ninh Phước",
        "provinceCode": "56"
      },
      {
        "code": "588",
        "name": "Huyện Thuận Bắc",
        "provinceCode": "56"
      },
      {
        "code": "589",
        "name": "Huyện Thuận Nam",
        "provinceCode": "56"
      }
    ]
  },
  {
    "code": "12",
    "name": "Tỉnh Lai Châu",
    "isMajor": false,
    "districts": [
      {
        "code": "105",
        "name": "Thành phố Lai Châu",
        "provinceCode": "12"
      },
      {
        "code": "106",
        "name": "Huyện Tam Đường",
        "provinceCode": "12"
      },
      {
        "code": "107",
        "name": "Huyện Mường Tè",
        "provinceCode": "12"
      },
      {
        "code": "108",
        "name": "Huyện Sìn Hồ",
        "provinceCode": "12"
      },
      {
        "code": "109",
        "name": "Huyện Phong Thổ",
        "provinceCode": "12"
      },
      {
        "code": "110",
        "name": "Huyện Than Uyên",
        "provinceCode": "12"
      },
      {
        "code": "111",
        "name": "Huyện Tân Uyên",
        "provinceCode": "12"
      },
      {
        "code": "112",
        "name": "Huyện Nậm Nhùn",
        "provinceCode": "12"
      }
    ]
  },
  {
    "code": "20",
    "name": "Tỉnh Lạng Sơn",
    "isMajor": false,
    "districts": [
      {
        "code": "178",
        "name": "Thành phố Lạng Sơn",
        "provinceCode": "20"
      },
      {
        "code": "180",
        "name": "Huyện Tràng Định",
        "provinceCode": "20"
      },
      {
        "code": "181",
        "name": "Huyện Bình Gia",
        "provinceCode": "20"
      },
      {
        "code": "182",
        "name": "Huyện Văn Lãng",
        "provinceCode": "20"
      },
      {
        "code": "183",
        "name": "Huyện Cao Lộc",
        "provinceCode": "20"
      },
      {
        "code": "184",
        "name": "Huyện Văn Quan",
        "provinceCode": "20"
      },
      {
        "code": "185",
        "name": "Huyện Bắc Sơn",
        "provinceCode": "20"
      },
      {
        "code": "186",
        "name": "Huyện Hữu Lũng",
        "provinceCode": "20"
      },
      {
        "code": "187",
        "name": "Huyện Chi Lăng",
        "provinceCode": "20"
      },
      {
        "code": "188",
        "name": "Huyện Lộc Bình",
        "provinceCode": "20"
      },
      {
        "code": "189",
        "name": "Huyện Đình Lập",
        "provinceCode": "20"
      }
    ]
  },
  {
    "code": "10",
    "name": "Tỉnh Lào Cai",
    "isMajor": false,
    "districts": [
      {
        "code": "080",
        "name": "Thành phố Lào Cai",
        "provinceCode": "10"
      },
      {
        "code": "082",
        "name": "Huyện Bát Xát",
        "provinceCode": "10"
      },
      {
        "code": "083",
        "name": "Huyện Mường Khương",
        "provinceCode": "10"
      },
      {
        "code": "084",
        "name": "Huyện Si Ma Cai",
        "provinceCode": "10"
      },
      {
        "code": "085",
        "name": "Huyện Bắc Hà",
        "provinceCode": "10"
      },
      {
        "code": "086",
        "name": "Huyện Bảo Thắng",
        "provinceCode": "10"
      },
      {
        "code": "087",
        "name": "Huyện Bảo Yên",
        "provinceCode": "10"
      },
      {
        "code": "088",
        "name": "Thị xã Sa Pa",
        "provinceCode": "10"
      },
      {
        "code": "089",
        "name": "Huyện Văn Bàn",
        "provinceCode": "10"
      },
      {
        "code": "132",
        "name": "Thành phố Yên Bái",
        "provinceCode": "10"
      },
      {
        "code": "133",
        "name": "Thị xã Nghĩa Lộ",
        "provinceCode": "10"
      },
      {
        "code": "135",
        "name": "Huyện Lục Yên",
        "provinceCode": "10"
      },
      {
        "code": "136",
        "name": "Huyện Văn Yên",
        "provinceCode": "10"
      },
      {
        "code": "137",
        "name": "Huyện Mù Căng Chải",
        "provinceCode": "10"
      },
      {
        "code": "138",
        "name": "Huyện Trấn Yên",
        "provinceCode": "10"
      },
      {
        "code": "139",
        "name": "Huyện Trạm Tấu",
        "provinceCode": "10"
      },
      {
        "code": "140",
        "name": "Huyện Văn Chấn",
        "provinceCode": "10"
      },
      {
        "code": "141",
        "name": "Huyện Yên Bình",
        "provinceCode": "10"
      }
    ]
  },
  {
    "code": "68",
    "name": "Tỉnh Lâm Đồng",
    "isMajor": false,
    "districts": [
      {
        "code": "593",
        "name": "Thành phố Phan Thiết",
        "provinceCode": "68"
      },
      {
        "code": "594",
        "name": "Thị xã La Gi",
        "provinceCode": "68"
      },
      {
        "code": "595",
        "name": "Huyện Tuy Phong",
        "provinceCode": "68"
      },
      {
        "code": "596",
        "name": "Huyện Bắc Bình",
        "provinceCode": "68"
      },
      {
        "code": "597",
        "name": "Huyện Hàm Thuận Bắc",
        "provinceCode": "68"
      },
      {
        "code": "598",
        "name": "Huyện Hàm Thuận Nam",
        "provinceCode": "68"
      },
      {
        "code": "599",
        "name": "Huyện Tánh Linh",
        "provinceCode": "68"
      },
      {
        "code": "600",
        "name": "Huyện Đức Linh",
        "provinceCode": "68"
      },
      {
        "code": "601",
        "name": "Huyện Hàm Tân",
        "provinceCode": "68"
      },
      {
        "code": "602",
        "name": "Huyện Phú Quí",
        "provinceCode": "68"
      },
      {
        "code": "660",
        "name": "Thành phố Gia Nghĩa",
        "provinceCode": "68"
      },
      {
        "code": "661",
        "name": "Huyện Đăk Glong",
        "provinceCode": "68"
      },
      {
        "code": "662",
        "name": "Huyện Cư Jút",
        "provinceCode": "68"
      },
      {
        "code": "663",
        "name": "Huyện Đắk Mil",
        "provinceCode": "68"
      },
      {
        "code": "664",
        "name": "Huyện Krông Nô",
        "provinceCode": "68"
      },
      {
        "code": "665",
        "name": "Huyện Đắk Song",
        "provinceCode": "68"
      },
      {
        "code": "666",
        "name": "Huyện Đắk R'Lấp",
        "provinceCode": "68"
      },
      {
        "code": "667",
        "name": "Huyện Tuy Đức",
        "provinceCode": "68"
      },
      {
        "code": "672",
        "name": "Thành phố Đà Lạt",
        "provinceCode": "68"
      },
      {
        "code": "673",
        "name": "Thành phố Bảo Lộc",
        "provinceCode": "68"
      },
      {
        "code": "674",
        "name": "Huyện Đam Rông",
        "provinceCode": "68"
      },
      {
        "code": "675",
        "name": "Huyện Lạc Dương",
        "provinceCode": "68"
      },
      {
        "code": "676",
        "name": "Huyện Lâm Hà",
        "provinceCode": "68"
      },
      {
        "code": "677",
        "name": "Huyện Đơn Dương",
        "provinceCode": "68"
      },
      {
        "code": "678",
        "name": "Huyện Đức Trọng",
        "provinceCode": "68"
      },
      {
        "code": "679",
        "name": "Huyện Di Linh",
        "provinceCode": "68"
      },
      {
        "code": "680",
        "name": "Huyện Bảo Lâm",
        "provinceCode": "68"
      },
      {
        "code": "682",
        "name": "Huyện Đạ Huoai",
        "provinceCode": "68"
      }
    ]
  },
  {
    "code": "40",
    "name": "Tỉnh Nghệ An",
    "isMajor": false,
    "districts": [
      {
        "code": "412",
        "name": "Thành phố Vinh",
        "provinceCode": "40"
      },
      {
        "code": "414",
        "name": "Thị xã Thái Hoà",
        "provinceCode": "40"
      },
      {
        "code": "415",
        "name": "Huyện Quế Phong",
        "provinceCode": "40"
      },
      {
        "code": "416",
        "name": "Huyện Quỳ Châu",
        "provinceCode": "40"
      },
      {
        "code": "417",
        "name": "Huyện Kỳ Sơn",
        "provinceCode": "40"
      },
      {
        "code": "418",
        "name": "Huyện Tương Dương",
        "provinceCode": "40"
      },
      {
        "code": "419",
        "name": "Huyện Nghĩa Đàn",
        "provinceCode": "40"
      },
      {
        "code": "420",
        "name": "Huyện Quỳ Hợp",
        "provinceCode": "40"
      },
      {
        "code": "421",
        "name": "Huyện Quỳnh Lưu",
        "provinceCode": "40"
      },
      {
        "code": "422",
        "name": "Huyện Con Cuông",
        "provinceCode": "40"
      },
      {
        "code": "423",
        "name": "Huyện Tân Kỳ",
        "provinceCode": "40"
      },
      {
        "code": "424",
        "name": "Huyện Anh Sơn",
        "provinceCode": "40"
      },
      {
        "code": "425",
        "name": "Huyện Diễn Châu",
        "provinceCode": "40"
      },
      {
        "code": "426",
        "name": "Huyện Yên Thành",
        "provinceCode": "40"
      },
      {
        "code": "427",
        "name": "Huyện Đô Lương",
        "provinceCode": "40"
      },
      {
        "code": "428",
        "name": "Huyện Thanh Chương",
        "provinceCode": "40"
      },
      {
        "code": "429",
        "name": "Huyện Nghi Lộc",
        "provinceCode": "40"
      },
      {
        "code": "430",
        "name": "Huyện Nam Đàn",
        "provinceCode": "40"
      },
      {
        "code": "431",
        "name": "Huyện Hưng Nguyên",
        "provinceCode": "40"
      },
      {
        "code": "432",
        "name": "Thị xã Hoàng Mai",
        "provinceCode": "40"
      }
    ]
  },
  {
    "code": "37",
    "name": "Tỉnh Ninh Bình",
    "isMajor": false,
    "districts": [
      {
        "code": "347",
        "name": "Thành phố Phủ Lý",
        "provinceCode": "37"
      },
      {
        "code": "349",
        "name": "Thị xã Duy Tiên",
        "provinceCode": "37"
      },
      {
        "code": "350",
        "name": "Thị xã Kim Bảng",
        "provinceCode": "37"
      },
      {
        "code": "351",
        "name": "Huyện Thanh Liêm",
        "provinceCode": "37"
      },
      {
        "code": "352",
        "name": "Huyện Bình Lục",
        "provinceCode": "37"
      },
      {
        "code": "353",
        "name": "Huyện Lý Nhân",
        "provinceCode": "37"
      },
      {
        "code": "356",
        "name": "Thành phố Nam Định",
        "provinceCode": "37"
      },
      {
        "code": "359",
        "name": "Huyện Vụ Bản",
        "provinceCode": "37"
      },
      {
        "code": "360",
        "name": "Huyện Ý Yên",
        "provinceCode": "37"
      },
      {
        "code": "361",
        "name": "Huyện Nghĩa Hưng",
        "provinceCode": "37"
      },
      {
        "code": "362",
        "name": "Huyện Nam Trực",
        "provinceCode": "37"
      },
      {
        "code": "363",
        "name": "Huyện Trực Ninh",
        "provinceCode": "37"
      },
      {
        "code": "364",
        "name": "Huyện Xuân Trường",
        "provinceCode": "37"
      },
      {
        "code": "365",
        "name": "Huyện Giao Thủy",
        "provinceCode": "37"
      },
      {
        "code": "366",
        "name": "Huyện Hải Hậu",
        "provinceCode": "37"
      },
      {
        "code": "370",
        "name": "Thành phố Tam Điệp",
        "provinceCode": "37"
      },
      {
        "code": "372",
        "name": "Huyện Nho Quan",
        "provinceCode": "37"
      },
      {
        "code": "373",
        "name": "Huyện Gia Viễn",
        "provinceCode": "37"
      },
      {
        "code": "374",
        "name": "Thành phố Hoa Lư",
        "provinceCode": "37"
      },
      {
        "code": "375",
        "name": "Huyện Yên Khánh",
        "provinceCode": "37"
      },
      {
        "code": "376",
        "name": "Huyện Kim Sơn",
        "provinceCode": "37"
      },
      {
        "code": "377",
        "name": "Huyện Yên Mô",
        "provinceCode": "37"
      }
    ]
  },
  {
    "code": "25",
    "name": "Tỉnh Phú Thọ",
    "isMajor": false,
    "districts": [
      {
        "code": "148",
        "name": "Thành phố Hòa Bình",
        "provinceCode": "25"
      },
      {
        "code": "150",
        "name": "Huyện Đà Bắc",
        "provinceCode": "25"
      },
      {
        "code": "152",
        "name": "Huyện Lương Sơn",
        "provinceCode": "25"
      },
      {
        "code": "153",
        "name": "Huyện Kim Bôi",
        "provinceCode": "25"
      },
      {
        "code": "154",
        "name": "Huyện Cao Phong",
        "provinceCode": "25"
      },
      {
        "code": "155",
        "name": "Huyện Tân Lạc",
        "provinceCode": "25"
      },
      {
        "code": "156",
        "name": "Huyện Mai Châu",
        "provinceCode": "25"
      },
      {
        "code": "157",
        "name": "Huyện Lạc Sơn",
        "provinceCode": "25"
      },
      {
        "code": "158",
        "name": "Huyện Yên Thủy",
        "provinceCode": "25"
      },
      {
        "code": "159",
        "name": "Huyện Lạc Thủy",
        "provinceCode": "25"
      },
      {
        "code": "227",
        "name": "Thành phố Việt Trì",
        "provinceCode": "25"
      },
      {
        "code": "228",
        "name": "Thị xã Phú Thọ",
        "provinceCode": "25"
      },
      {
        "code": "230",
        "name": "Huyện Đoan Hùng",
        "provinceCode": "25"
      },
      {
        "code": "231",
        "name": "Huyện Hạ Hoà",
        "provinceCode": "25"
      },
      {
        "code": "232",
        "name": "Huyện Thanh Ba",
        "provinceCode": "25"
      },
      {
        "code": "233",
        "name": "Huyện Phù Ninh",
        "provinceCode": "25"
      },
      {
        "code": "234",
        "name": "Huyện Yên Lập",
        "provinceCode": "25"
      },
      {
        "code": "235",
        "name": "Huyện Cẩm Khê",
        "provinceCode": "25"
      },
      {
        "code": "236",
        "name": "Huyện Tam Nông",
        "provinceCode": "25"
      },
      {
        "code": "237",
        "name": "Huyện Lâm Thao",
        "provinceCode": "25"
      },
      {
        "code": "238",
        "name": "Huyện Thanh Sơn",
        "provinceCode": "25"
      },
      {
        "code": "239",
        "name": "Huyện Thanh Thuỷ",
        "provinceCode": "25"
      },
      {
        "code": "240",
        "name": "Huyện Tân Sơn",
        "provinceCode": "25"
      },
      {
        "code": "243",
        "name": "Thành phố Vĩnh Yên",
        "provinceCode": "25"
      },
      {
        "code": "244",
        "name": "Thành phố Phúc Yên",
        "provinceCode": "25"
      },
      {
        "code": "246",
        "name": "Huyện Lập Thạch",
        "provinceCode": "25"
      },
      {
        "code": "247",
        "name": "Huyện Tam Dương",
        "provinceCode": "25"
      },
      {
        "code": "248",
        "name": "Huyện Tam Đảo",
        "provinceCode": "25"
      },
      {
        "code": "249",
        "name": "Huyện Bình Xuyên",
        "provinceCode": "25"
      },
      {
        "code": "251",
        "name": "Huyện Yên Lạc",
        "provinceCode": "25"
      },
      {
        "code": "252",
        "name": "Huyện Vĩnh Tường",
        "provinceCode": "25"
      },
      {
        "code": "253",
        "name": "Huyện Sông Lô",
        "provinceCode": "25"
      }
    ]
  },
  {
    "code": "51",
    "name": "Tỉnh Quảng Ngãi",
    "isMajor": false,
    "districts": [
      {
        "code": "522",
        "name": "Thành phố Quảng Ngãi",
        "provinceCode": "51"
      },
      {
        "code": "524",
        "name": "Huyện Bình Sơn",
        "provinceCode": "51"
      },
      {
        "code": "525",
        "name": "Huyện Trà Bồng",
        "provinceCode": "51"
      },
      {
        "code": "527",
        "name": "Huyện Sơn Tịnh",
        "provinceCode": "51"
      },
      {
        "code": "528",
        "name": "Huyện Tư Nghĩa",
        "provinceCode": "51"
      },
      {
        "code": "529",
        "name": "Huyện Sơn Hà",
        "provinceCode": "51"
      },
      {
        "code": "530",
        "name": "Huyện Sơn Tây",
        "provinceCode": "51"
      },
      {
        "code": "531",
        "name": "Huyện Minh Long",
        "provinceCode": "51"
      },
      {
        "code": "532",
        "name": "Huyện Nghĩa Hành",
        "provinceCode": "51"
      },
      {
        "code": "533",
        "name": "Huyện Mộ Đức",
        "provinceCode": "51"
      },
      {
        "code": "534",
        "name": "Thị xã Đức Phổ",
        "provinceCode": "51"
      },
      {
        "code": "535",
        "name": "Huyện Ba Tơ",
        "provinceCode": "51"
      },
      {
        "code": "536",
        "name": "Huyện Lý Sơn",
        "provinceCode": "51"
      },
      {
        "code": "608",
        "name": "Thành phố Kon Tum",
        "provinceCode": "51"
      },
      {
        "code": "610",
        "name": "Huyện Đắk Glei",
        "provinceCode": "51"
      },
      {
        "code": "611",
        "name": "Huyện Ngọc Hồi",
        "provinceCode": "51"
      },
      {
        "code": "612",
        "name": "Huyện Đắk Tô",
        "provinceCode": "51"
      },
      {
        "code": "613",
        "name": "Huyện Kon Plông",
        "provinceCode": "51"
      },
      {
        "code": "614",
        "name": "Huyện Kon Rẫy",
        "provinceCode": "51"
      },
      {
        "code": "615",
        "name": "Huyện Đắk Hà",
        "provinceCode": "51"
      },
      {
        "code": "616",
        "name": "Huyện Sa Thầy",
        "provinceCode": "51"
      },
      {
        "code": "617",
        "name": "Huyện Tu Mơ Rông",
        "provinceCode": "51"
      },
      {
        "code": "618",
        "name": "Huyện Ia H' Drai",
        "provinceCode": "51"
      }
    ]
  },
  {
    "code": "22",
    "name": "Tỉnh Quảng Ninh",
    "isMajor": false,
    "districts": [
      {
        "code": "193",
        "name": "Thành phố Hạ Long",
        "provinceCode": "22"
      },
      {
        "code": "194",
        "name": "Thành phố Móng Cái",
        "provinceCode": "22"
      },
      {
        "code": "195",
        "name": "Thành phố Cẩm Phả",
        "provinceCode": "22"
      },
      {
        "code": "196",
        "name": "Thành phố Uông Bí",
        "provinceCode": "22"
      },
      {
        "code": "198",
        "name": "Huyện Bình Liêu",
        "provinceCode": "22"
      },
      {
        "code": "199",
        "name": "Huyện Tiên Yên",
        "provinceCode": "22"
      },
      {
        "code": "200",
        "name": "Huyện Đầm Hà",
        "provinceCode": "22"
      },
      {
        "code": "201",
        "name": "Huyện Hải Hà",
        "provinceCode": "22"
      },
      {
        "code": "202",
        "name": "Huyện Ba Chẽ",
        "provinceCode": "22"
      },
      {
        "code": "203",
        "name": "Huyện Vân Đồn",
        "provinceCode": "22"
      },
      {
        "code": "205",
        "name": "Thành phố Đông Triều",
        "provinceCode": "22"
      },
      {
        "code": "206",
        "name": "Thị xã Quảng Yên",
        "provinceCode": "22"
      },
      {
        "code": "207",
        "name": "Huyện Cô Tô",
        "provinceCode": "22"
      }
    ]
  },
  {
    "code": "45",
    "name": "Tỉnh Quảng Trị",
    "isMajor": false,
    "districts": [
      {
        "code": "450",
        "name": "Thành Phố Đồng Hới",
        "provinceCode": "45"
      },
      {
        "code": "452",
        "name": "Huyện Minh Hóa",
        "provinceCode": "45"
      },
      {
        "code": "453",
        "name": "Huyện Tuyên Hóa",
        "provinceCode": "45"
      },
      {
        "code": "454",
        "name": "Huyện Quảng Trạch",
        "provinceCode": "45"
      },
      {
        "code": "455",
        "name": "Huyện Bố Trạch",
        "provinceCode": "45"
      },
      {
        "code": "456",
        "name": "Huyện Quảng Ninh",
        "provinceCode": "45"
      },
      {
        "code": "457",
        "name": "Huyện Lệ Thủy",
        "provinceCode": "45"
      },
      {
        "code": "458",
        "name": "Thị xã Ba Đồn",
        "provinceCode": "45"
      },
      {
        "code": "461",
        "name": "Thành phố Đông Hà",
        "provinceCode": "45"
      },
      {
        "code": "462",
        "name": "Thị xã Quảng Trị",
        "provinceCode": "45"
      },
      {
        "code": "464",
        "name": "Huyện Vĩnh Linh",
        "provinceCode": "45"
      },
      {
        "code": "465",
        "name": "Huyện Hướng Hóa",
        "provinceCode": "45"
      },
      {
        "code": "466",
        "name": "Huyện Gio Linh",
        "provinceCode": "45"
      },
      {
        "code": "467",
        "name": "Huyện Đa Krông",
        "provinceCode": "45"
      },
      {
        "code": "468",
        "name": "Huyện Cam Lộ",
        "provinceCode": "45"
      },
      {
        "code": "469",
        "name": "Huyện Triệu Phong",
        "provinceCode": "45"
      },
      {
        "code": "470",
        "name": "Huyện Hải Lăng",
        "provinceCode": "45"
      },
      {
        "code": "471",
        "name": "Huyện Cồn Cỏ",
        "provinceCode": "45"
      }
    ]
  },
  {
    "code": "14",
    "name": "Tỉnh Sơn La",
    "isMajor": false,
    "districts": [
      {
        "code": "116",
        "name": "Thành phố Sơn La",
        "provinceCode": "14"
      },
      {
        "code": "118",
        "name": "Huyện Quỳnh Nhai",
        "provinceCode": "14"
      },
      {
        "code": "119",
        "name": "Huyện Thuận Châu",
        "provinceCode": "14"
      },
      {
        "code": "120",
        "name": "Huyện Mường La",
        "provinceCode": "14"
      },
      {
        "code": "121",
        "name": "Huyện Bắc Yên",
        "provinceCode": "14"
      },
      {
        "code": "122",
        "name": "Huyện Phù Yên",
        "provinceCode": "14"
      },
      {
        "code": "123",
        "name": "Huyện Mộc Châu",
        "provinceCode": "14"
      },
      {
        "code": "124",
        "name": "Huyện Yên Châu",
        "provinceCode": "14"
      },
      {
        "code": "125",
        "name": "Huyện Mai Sơn",
        "provinceCode": "14"
      },
      {
        "code": "126",
        "name": "Huyện Sông Mã",
        "provinceCode": "14"
      },
      {
        "code": "127",
        "name": "Huyện Sốp Cộp",
        "provinceCode": "14"
      },
      {
        "code": "128",
        "name": "Huyện Vân Hồ",
        "provinceCode": "14"
      }
    ]
  },
  {
    "code": "72",
    "name": "Tỉnh Tây Ninh",
    "isMajor": false,
    "districts": [
      {
        "code": "703",
        "name": "Thành phố Tây Ninh",
        "provinceCode": "72"
      },
      {
        "code": "705",
        "name": "Huyện Tân Biên",
        "provinceCode": "72"
      },
      {
        "code": "706",
        "name": "Huyện Tân Châu",
        "provinceCode": "72"
      },
      {
        "code": "707",
        "name": "Huyện Dương Minh Châu",
        "provinceCode": "72"
      },
      {
        "code": "708",
        "name": "Huyện Châu Thành",
        "provinceCode": "72"
      },
      {
        "code": "709",
        "name": "Thị xã Hòa Thành",
        "provinceCode": "72"
      },
      {
        "code": "710",
        "name": "Huyện Gò Dầu",
        "provinceCode": "72"
      },
      {
        "code": "711",
        "name": "Huyện Bến Cầu",
        "provinceCode": "72"
      },
      {
        "code": "712",
        "name": "Thị xã Trảng Bàng",
        "provinceCode": "72"
      },
      {
        "code": "794",
        "name": "Thành phố Tân An",
        "provinceCode": "72"
      },
      {
        "code": "795",
        "name": "Thị xã Kiến Tường",
        "provinceCode": "72"
      },
      {
        "code": "796",
        "name": "Huyện Tân Hưng",
        "provinceCode": "72"
      },
      {
        "code": "797",
        "name": "Huyện Vĩnh Hưng",
        "provinceCode": "72"
      },
      {
        "code": "798",
        "name": "Huyện Mộc Hóa",
        "provinceCode": "72"
      },
      {
        "code": "799",
        "name": "Huyện Tân Thạnh",
        "provinceCode": "72"
      },
      {
        "code": "800",
        "name": "Huyện Thạnh Hóa",
        "provinceCode": "72"
      },
      {
        "code": "801",
        "name": "Huyện Đức Huệ",
        "provinceCode": "72"
      },
      {
        "code": "802",
        "name": "Huyện Đức Hòa",
        "provinceCode": "72"
      },
      {
        "code": "803",
        "name": "Huyện Bến Lức",
        "provinceCode": "72"
      },
      {
        "code": "804",
        "name": "Huyện Thủ Thừa",
        "provinceCode": "72"
      },
      {
        "code": "805",
        "name": "Huyện Tân Trụ",
        "provinceCode": "72"
      },
      {
        "code": "806",
        "name": "Huyện Cần Đước",
        "provinceCode": "72"
      },
      {
        "code": "807",
        "name": "Huyện Cần Giuộc",
        "provinceCode": "72"
      },
      {
        "code": "808",
        "name": "Huyện Châu Thành",
        "provinceCode": "72"
      }
    ]
  },
  {
    "code": "19",
    "name": "Tỉnh Thái Nguyên",
    "isMajor": false,
    "districts": [
      {
        "code": "058",
        "name": "Thành Phố Bắc Kạn",
        "provinceCode": "19"
      },
      {
        "code": "060",
        "name": "Huyện Pác Nặm",
        "provinceCode": "19"
      },
      {
        "code": "061",
        "name": "Huyện Ba Bể",
        "provinceCode": "19"
      },
      {
        "code": "062",
        "name": "Huyện Ngân Sơn",
        "provinceCode": "19"
      },
      {
        "code": "063",
        "name": "Huyện Bạch Thông",
        "provinceCode": "19"
      },
      {
        "code": "064",
        "name": "Huyện Chợ Đồn",
        "provinceCode": "19"
      },
      {
        "code": "065",
        "name": "Huyện Chợ Mới",
        "provinceCode": "19"
      },
      {
        "code": "066",
        "name": "Huyện Na Rì",
        "provinceCode": "19"
      },
      {
        "code": "164",
        "name": "Thành phố Thái Nguyên",
        "provinceCode": "19"
      },
      {
        "code": "165",
        "name": "Thành phố Sông Công",
        "provinceCode": "19"
      },
      {
        "code": "167",
        "name": "Huyện Định Hóa",
        "provinceCode": "19"
      },
      {
        "code": "168",
        "name": "Huyện Phú Lương",
        "provinceCode": "19"
      },
      {
        "code": "169",
        "name": "Huyện Đồng Hỷ",
        "provinceCode": "19"
      },
      {
        "code": "170",
        "name": "Huyện Võ Nhai",
        "provinceCode": "19"
      },
      {
        "code": "171",
        "name": "Huyện Đại Từ",
        "provinceCode": "19"
      },
      {
        "code": "172",
        "name": "Thành phố Phổ Yên",
        "provinceCode": "19"
      },
      {
        "code": "173",
        "name": "Huyện Phú Bình",
        "provinceCode": "19"
      }
    ]
  },
  {
    "code": "38",
    "name": "Tỉnh Thanh Hóa",
    "isMajor": false,
    "districts": [
      {
        "code": "380",
        "name": "Thành phố Thanh Hóa",
        "provinceCode": "38"
      },
      {
        "code": "381",
        "name": "Thị xã Bỉm Sơn",
        "provinceCode": "38"
      },
      {
        "code": "382",
        "name": "Thành phố Sầm Sơn",
        "provinceCode": "38"
      },
      {
        "code": "384",
        "name": "Huyện Mường Lát",
        "provinceCode": "38"
      },
      {
        "code": "385",
        "name": "Huyện Quan Hóa",
        "provinceCode": "38"
      },
      {
        "code": "386",
        "name": "Huyện Bá Thước",
        "provinceCode": "38"
      },
      {
        "code": "387",
        "name": "Huyện Quan Sơn",
        "provinceCode": "38"
      },
      {
        "code": "388",
        "name": "Huyện Lang Chánh",
        "provinceCode": "38"
      },
      {
        "code": "389",
        "name": "Huyện Ngọc Lặc",
        "provinceCode": "38"
      },
      {
        "code": "390",
        "name": "Huyện Cẩm Thủy",
        "provinceCode": "38"
      },
      {
        "code": "391",
        "name": "Huyện Thạch Thành",
        "provinceCode": "38"
      },
      {
        "code": "392",
        "name": "Huyện Hà Trung",
        "provinceCode": "38"
      },
      {
        "code": "393",
        "name": "Huyện Vĩnh Lộc",
        "provinceCode": "38"
      },
      {
        "code": "394",
        "name": "Huyện Yên Định",
        "provinceCode": "38"
      },
      {
        "code": "395",
        "name": "Huyện Thọ Xuân",
        "provinceCode": "38"
      },
      {
        "code": "396",
        "name": "Huyện Thường Xuân",
        "provinceCode": "38"
      },
      {
        "code": "397",
        "name": "Huyện Triệu Sơn",
        "provinceCode": "38"
      },
      {
        "code": "398",
        "name": "Huyện Thiệu Hóa",
        "provinceCode": "38"
      },
      {
        "code": "399",
        "name": "Huyện Hoằng Hóa",
        "provinceCode": "38"
      },
      {
        "code": "400",
        "name": "Huyện Hậu Lộc",
        "provinceCode": "38"
      },
      {
        "code": "401",
        "name": "Huyện Nga Sơn",
        "provinceCode": "38"
      },
      {
        "code": "402",
        "name": "Huyện Như Xuân",
        "provinceCode": "38"
      },
      {
        "code": "403",
        "name": "Huyện Như Thanh",
        "provinceCode": "38"
      },
      {
        "code": "404",
        "name": "Huyện Nông Cống",
        "provinceCode": "38"
      },
      {
        "code": "406",
        "name": "Huyện Quảng Xương",
        "provinceCode": "38"
      },
      {
        "code": "407",
        "name": "Thị xã Nghi Sơn",
        "provinceCode": "38"
      }
    ]
  },
  {
    "code": "08",
    "name": "Tỉnh Tuyên Quang",
    "isMajor": false,
    "districts": [
      {
        "code": "024",
        "name": "Thành phố Hà Giang",
        "provinceCode": "08"
      },
      {
        "code": "026",
        "name": "Huyện Đồng Văn",
        "provinceCode": "08"
      },
      {
        "code": "027",
        "name": "Huyện Mèo Vạc",
        "provinceCode": "08"
      },
      {
        "code": "028",
        "name": "Huyện Yên Minh",
        "provinceCode": "08"
      },
      {
        "code": "029",
        "name": "Huyện Quản Bạ",
        "provinceCode": "08"
      },
      {
        "code": "030",
        "name": "Huyện Vị Xuyên",
        "provinceCode": "08"
      },
      {
        "code": "031",
        "name": "Huyện Bắc Mê",
        "provinceCode": "08"
      },
      {
        "code": "032",
        "name": "Huyện Hoàng Su Phì",
        "provinceCode": "08"
      },
      {
        "code": "033",
        "name": "Huyện Xín Mần",
        "provinceCode": "08"
      },
      {
        "code": "034",
        "name": "Huyện Bắc Quang",
        "provinceCode": "08"
      },
      {
        "code": "035",
        "name": "Huyện Quang Bình",
        "provinceCode": "08"
      },
      {
        "code": "070",
        "name": "Thành phố Tuyên Quang",
        "provinceCode": "08"
      },
      {
        "code": "071",
        "name": "Huyện Lâm Bình",
        "provinceCode": "08"
      },
      {
        "code": "072",
        "name": "Huyện Na Hang",
        "provinceCode": "08"
      },
      {
        "code": "073",
        "name": "Huyện Chiêm Hóa",
        "provinceCode": "08"
      },
      {
        "code": "074",
        "name": "Huyện Hàm Yên",
        "provinceCode": "08"
      },
      {
        "code": "075",
        "name": "Huyện Yên Sơn",
        "provinceCode": "08"
      },
      {
        "code": "076",
        "name": "Huyện Sơn Dương",
        "provinceCode": "08"
      }
    ]
  },
  {
    "code": "86",
    "name": "Tỉnh Vĩnh Long",
    "isMajor": false,
    "districts": [
      {
        "code": "829",
        "name": "Thành phố Bến Tre",
        "provinceCode": "86"
      },
      {
        "code": "831",
        "name": "Huyện Châu Thành",
        "provinceCode": "86"
      },
      {
        "code": "832",
        "name": "Huyện Chợ Lách",
        "provinceCode": "86"
      },
      {
        "code": "833",
        "name": "Huyện Mỏ Cày Nam",
        "provinceCode": "86"
      },
      {
        "code": "834",
        "name": "Huyện Giồng Trôm",
        "provinceCode": "86"
      },
      {
        "code": "835",
        "name": "Huyện Bình Đại",
        "provinceCode": "86"
      },
      {
        "code": "836",
        "name": "Huyện Ba Tri",
        "provinceCode": "86"
      },
      {
        "code": "837",
        "name": "Huyện Thạnh Phú",
        "provinceCode": "86"
      },
      {
        "code": "838",
        "name": "Huyện Mỏ Cày Bắc",
        "provinceCode": "86"
      },
      {
        "code": "842",
        "name": "Thành phố Trà Vinh",
        "provinceCode": "86"
      },
      {
        "code": "844",
        "name": "Huyện Càng Long",
        "provinceCode": "86"
      },
      {
        "code": "845",
        "name": "Huyện Cầu Kè",
        "provinceCode": "86"
      },
      {
        "code": "846",
        "name": "Huyện Tiểu Cần",
        "provinceCode": "86"
      },
      {
        "code": "847",
        "name": "Huyện Châu Thành",
        "provinceCode": "86"
      },
      {
        "code": "848",
        "name": "Huyện Cầu Ngang",
        "provinceCode": "86"
      },
      {
        "code": "849",
        "name": "Huyện Trà Cú",
        "provinceCode": "86"
      },
      {
        "code": "850",
        "name": "Huyện Duyên Hải",
        "provinceCode": "86"
      },
      {
        "code": "851",
        "name": "Thị xã Duyên Hải",
        "provinceCode": "86"
      },
      {
        "code": "855",
        "name": "Thành phố Vĩnh Long",
        "provinceCode": "86"
      },
      {
        "code": "857",
        "name": "Huyện Long Hồ",
        "provinceCode": "86"
      },
      {
        "code": "858",
        "name": "Huyện Mang Thít",
        "provinceCode": "86"
      },
      {
        "code": "859",
        "name": "Huyện Vũng Liêm",
        "provinceCode": "86"
      },
      {
        "code": "860",
        "name": "Huyện Tam Bình",
        "provinceCode": "86"
      },
      {
        "code": "861",
        "name": "Thị xã Bình Minh",
        "provinceCode": "86"
      },
      {
        "code": "862",
        "name": "Huyện Trà Ôn",
        "provinceCode": "86"
      },
      {
        "code": "863",
        "name": "Huyện Bình Tân",
        "provinceCode": "86"
      }
    ]
  }
]

// Tiện ích tra cứu nhanh
export const getProvinceByCode = (code?: string): Province | undefined => {
  if (!code) return undefined
  return administrativeData.find((p) => p.code === code)
}

export const getDistrictByCode = (provinceCode?: string, districtCode?: string): District | undefined => {
  if (!districtCode) return undefined
  const prov = getProvinceByCode(provinceCode)
  if (prov) {
    return prov.districts.find((d) => d.code === districtCode)
  }
  for (const p of administrativeData) {
    const found = p.districts.find((d) => d.code === districtCode)
    if (found) return found
  }
  return undefined
}

export const getDistrictsOfProvince = (provinceCode?: string): District[] => {
  if (!provinceCode) return []
  const prov = getProvinceByCode(provinceCode)
  return prov ? prov.districts : []
}

// Danh sách quận chuẩn dùng làm fallback / backward compatibility cho data.ts
export const allPopularDistricts = administrativeData.flatMap((p) => p.districts)
