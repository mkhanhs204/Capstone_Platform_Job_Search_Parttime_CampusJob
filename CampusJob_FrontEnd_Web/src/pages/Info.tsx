import { useEffect, type ReactNode } from "react"
import { linkBtn } from "../components/ui"

type Section = { title: string; content: ReactNode }
type InfoPage = { title: string; description: string; sections: Section[] }

const supportEmail = "hotro@campusjob.vn"
const contactHref = (subject: string) => "mailto:" + supportEmail + "?subject=" + encodeURIComponent(subject)

const documents = {
  help: {
    title: "Trung tâm trợ giúp",
    description: "Hướng dẫn tìm việc, nộp hồ sơ và quản lý tài khoản trên CampusJob.",
    sections: [
      {
        title: "Làm sao để tìm việc phù hợp với lịch học?",
        content: <p>Mở <a href="/jobs">Việc làm</a> để tìm theo từ khóa, khu vực và loại công việc. Bạn có thể cập nhật <a href="/schedule">Lịch cá nhân</a> và <a href="/preferences">Tiêu chí tìm việc</a> để nhận gợi ý phù hợp hơn.</p>,
      },
      {
        title: "Nộp hồ sơ và xem kết quả ứng tuyển ở đâu?",
        content: <p>Đăng nhập tài khoản ứng viên, mở tin tuyển dụng và chọn ứng tuyển. Xem lại ca hoặc dự án, bổ sung hồ sơ theo yêu cầu của tin rồi xác nhận. Theo dõi trạng thái đơn và lời mời trong <a href="/applications">Việc của tôi</a>.</p>,
      },
      {
        title: "Tôi quên mật khẩu hoặc chưa nhận được mã OTP",
        content: <p>Vào trang <a href="/forgot">Quên mật khẩu</a>, nhập email đã đăng ký và làm theo hướng dẫn đặt lại bằng mã OTP. Nếu chưa nhận được mã, kiểm tra thư rác và địa chỉ email trước khi yêu cầu gửi lại.</p>,
      },
      {
        title: "Nhà tuyển dụng bắt đầu đăng tin như thế nào?",
        content: <p>Đăng nhập tài khoản nhà tuyển dụng và cập nhật <a href="/r/company">Hồ sơ công ty</a>. Hoàn tất xác minh khi hệ thống yêu cầu, kiểm tra số lượt đăng hiện có và tạo tin với mô tả công việc, lịch làm và mức trả rõ ràng.</p>,
      },
      {
        title: "Tôi đã thanh toán nhưng chưa thấy lượt đăng tin",
        content: <p>Vào <a href="/r/packages">Gói đăng tin</a> để kiểm tra lịch sử giao dịch. Nếu đã chuyển khoản nhưng lượt đăng chưa được cập nhật, gửi mã đơn hàng qua <a href="/info/complaint">Khiếu nại &amp; báo cáo</a> để được đối soát trước khi thanh toán lại.</p>,
      },
      {
        title: "Tôi gặp tin đáng ngờ hoặc nội dung vi phạm",
        content: <p>Dùng nút báo cáo ở tin tuyển dụng, bài viết hoặc bình luận liên quan. Xem <a href="/info/complaint">hướng dẫn gửi báo cáo</a> để biết cần cung cấp thông tin gì.</p>,
      },
    ],
  },
  terms: {
    title: "Điều khoản sử dụng",
    description: "Quy định dành cho ứng viên và nhà tuyển dụng khi sử dụng CampusJob.",
    sections: [
      {
        title: "Phạm vi dịch vụ",
        content: <p>CampusJob cung cấp công cụ đăng tin, tìm việc, ứng tuyển và quản lý tuyển dụng. Ứng viên và nhà tuyển dụng trực tiếp thống nhất công việc, lịch làm, mức trả và các điều kiện thực hiện. CampusJob chịu trách nhiệm đối với dịch vụ do mình cung cấp theo quy định áp dụng.</p>,
      },
      {
        title: "Tài khoản và nội dung đăng tải",
        content: <p>Cung cấp thông tin chính xác, đăng ký đúng vai trò và cập nhật khi có thay đổi. Giữ an toàn cho mật khẩu và mã OTP. Chỉ đăng nội dung, hình ảnh và hồ sơ mà bạn có quyền sử dụng. Hành vi mạo danh, quấy rối, lừa đảo và công khai trái phép thông tin cá nhân bị cấm.</p>,
      },
      {
        title: "Ứng tuyển và tuyển dụng",
        content: <>
          <p>Ứng viên cần gửi hồ sơ trung thực, kiểm tra yêu cầu và lịch làm trước khi xác nhận lời mời, đồng thời thông báo sớm khi có thay đổi ảnh hưởng đến việc nhận ca hoặc bàn giao công việc.</p>
          <p>Nhà tuyển dụng phải cung cấp thông tin trung thực về công việc, thời gian, địa điểm và quyền lợi. Nhà tuyển dụng không được yêu cầu ứng viên nộp phí ứng tuyển, chuyển tiền đặt cọc hay mua hàng để được nhận việc. Dữ liệu ứng viên được sử dụng cho mục đích tuyển dụng liên quan.</p>
        </>,
      },
      {
        title: "Gói đăng tin và thanh toán",
        content: <p>Trước khi mua gói, kiểm tra giá, số lượt đăng và điều kiện áp dụng hiển thị khi đặt mua. Gói đăng tin được thanh toán qua PayOS. Nếu cần đối soát giao dịch hoặc đề nghị hoàn tiền, gửi mã đơn hàng qua <a href="/info/complaint">Khiếu nại &amp; báo cáo</a> để được xem xét theo thông tin giao dịch và quy định áp dụng.</p>,
      },
      {
        title: "Xử lý vi phạm và khiếu nại",
        content: <p>CampusJob có thể yêu cầu chỉnh sửa, ẩn nội dung vi phạm hoặc hạn chế tài khoản tùy tính chất sự việc. Bạn có thể gửi thông tin bổ sung hoặc yêu cầu xem xét lại qua <a href="/info/complaint">Khiếu nại &amp; báo cáo</a>. Bạn vẫn có thể liên hệ cơ quan có thẩm quyền để bảo vệ quyền và lợi ích hợp pháp của mình.</p>,
      },
      {
        title: "Dữ liệu cá nhân và cập nhật điều khoản",
        content: <p>Xem <a href="/info/privacy">Chính sách bảo mật</a> để biết cách dữ liệu được xử lý và cách gửi yêu cầu liên quan. Phiên bản hiện hành của điều khoản được công bố tại trang này.</p>,
      },
    ],
  },
  privacy: {
    title: "Chính sách bảo mật",
    description: "Cách CampusJob xử lý dữ liệu khi bạn sử dụng tài khoản, tìm việc hoặc tuyển dụng.",
    sections: [
      {
        title: "Dữ liệu được xử lý",
        content: <ul className="list-disc space-y-2 pl-5">
          <li>Thông tin tài khoản gồm họ tên, tên đăng nhập, email, số điện thoại và thông tin xác thực.</li>
          <li>Thông tin ứng viên gồm hồ sơ nghề nghiệp, CV, kỹ năng, kinh nghiệm, lịch rảnh, tiêu chí tìm việc và hoạt động ứng tuyển.</li>
          <li>Thông tin tuyển dụng gồm hồ sơ doanh nghiệp, thông tin liên hệ, tài liệu xác minh được yêu cầu, tin đăng và thông tin giao dịch gói.</li>
          <li>Nội dung cộng đồng, báo cáo và tệp bằng chứng bạn gửi, cùng dữ liệu phiên đăng nhập và nhật ký phục vụ bảo mật, quản trị.</li>
        </ul>,
      },
      {
        title: "Mục đích sử dụng",
        content: <p>CampusJob sử dụng dữ liệu để vận hành tài khoản, xác minh thông tin, hiển thị và gợi ý việc làm, xử lý ứng tuyển, gửi thông báo, đối soát giao dịch và xử lý vi phạm. Cookie phiên và bộ nhớ trình duyệt hỗ trợ duy trì đăng nhập và lưu một số tùy chọn của bạn.</p>,
      },
      {
        title: "Ai có thể xem hoặc nhận dữ liệu?",
        content: <>
          <p>Nhà tuyển dụng nhận thông tin cần thiết để xử lý hồ sơ bạn gửi. Quyền truy cập CV và thông tin liên hệ phụ thuộc vào quyền của người xem và bước xử lý hồ sơ. Bài viết cộng đồng và nội dung trên hồ sơ nhà tuyển dụng công khai có thể được người khác xem.</p>
          <p>Một số dữ liệu được xử lý qua dịch vụ hỗ trợ, chẳng hạn Google khi bạn chọn đăng nhập bằng Google, dịch vụ AI Gemini của Google khi bạn cho phép AI đánh giá hồ sơ, PayOS khi thanh toán, và dịch vụ gửi email hoặc lưu trữ tệp. Dữ liệu cũng có thể được cung cấp cho cơ quan có thẩm quyền khi có căn cứ theo quy định pháp luật.</p>
        </>,
      },
      {
        title: "Đánh giá hồ sơ bằng AI",
        content: <>
          <p>Khi tin tuyển dụng có tiêu chí sàng lọc, bạn có thể cho phép AI hỗ trợ đánh giá hồ sơ lúc nộp đơn. Ô này không được đánh dấu sẵn. Không chọn thì bạn vẫn nộp đơn bình thường và nhà tuyển dụng tự xem hồ sơ.</p>
          <ul className="list-disc space-y-2 pl-5">
            <li><strong>Gửi cho dịch vụ AI Gemini của Google (máy chủ ở nước ngoài):</strong> nội dung tin và tiêu chí, ca bạn đăng ký, kỹ năng, kinh nghiệm, giới thiệu bản thân, ngành yêu thích, số việc đã hoàn thành, số lần vắng ca, điểm đánh giá, chữ trong CV đính kèm, lời nhắn và chú thích portfolio. Phần chữ bạn tự viết được che thông tin cá nhân trước khi gửi.</li>
            <li><strong>Không gửi:</strong> họ tên, giới tính, ngày sinh, tuổi, địa chỉ, email, số điện thoại, link cá nhân, số giấy tờ, tệp CV, hình ảnh và video.</li>
            <li>Tiêu chí về tuổi, khu vực, số ca vắng, số việc đã làm do CampusJob tự xét. Tiêu chí về giới tính, hôn nhân, dân tộc, tôn giáo, quê quán do nhà tuyển dụng tự xem.</li>
          </ul>
          <p>Việc che được làm tự động theo quy tắc nên có thể không nhận ra hết, ví dụ tên người khác viết trong câu văn. Bạn không nên ghi thông tin không cần thiết vào CV và lời nhắn. Để rút lại sự đồng ý cho đơn đã nộp, gửi email đến <a href={contactHref("CampusJob - Rút đồng ý dùng AI")}>{supportEmail}</a>.</p>
        </>,
      },
      {
        title: "Lưu giữ và bảo vệ dữ liệu",
        content: <p>Thời gian lưu giữ phụ thuộc vào mục đích xử lý, nhu cầu giải quyết giao dịch hoặc tranh chấp và nghĩa vụ pháp lý liên quan. CampusJob sử dụng cơ chế xác thực và phân quyền truy cập để bảo vệ tài khoản và hồ sơ. Bạn nên che thông tin không liên quan trước khi gửi hình ảnh hoặc tài liệu kèm theo báo cáo.</p>,
      },
      {
        title: "Quyền của bạn và cách gửi yêu cầu",
        content: <>
          <p>Bạn có thể kiểm tra và chỉnh sửa thông tin trong tài khoản. Theo quy định áp dụng, bạn có thể đề nghị được cung cấp, chỉnh sửa, xóa hoặc hạn chế xử lý dữ liệu, phản đối việc xử lý hoặc rút lại sự đồng ý. Tham khảo <a href="https://vanban.chinhphu.vn/?docid=214590&pageid=27160">Luật Bảo vệ dữ liệu cá nhân</a> và <a href="https://vanban.chinhphu.vn/?docid=216387&pageid=27160">Nghị định 356/2025/NĐ-CP</a>.</p>
          <p>Gửi yêu cầu đến <a href={contactHref("CampusJob - Yêu cầu về dữ liệu cá nhân")}>{supportEmail}</a> từ email gắn với tài khoản. Mô tả yêu cầu và dữ liệu liên quan để CampusJob có thể xác minh và phản hồi. Không gửi mật khẩu, mã OTP hay giấy tờ định danh qua email khi chưa được hướng dẫn qua kênh xác minh phù hợp.</p>
        </>,
      },
    ],
  },
  complaint: {
    title: "Khiếu nại & báo cáo",
    description: "Chọn cách gửi phù hợp khi gặp tin tuyển dụng đáng ngờ, nội dung vi phạm hoặc sự cố tài khoản và thanh toán.",
    sections: [
      {
        title: "Báo cáo nội dung trên CampusJob",
        content: <ul className="list-disc space-y-2 pl-5">
          <li><strong>Tin tuyển dụng.</strong> Mở chi tiết tin và chọn <strong>Báo cáo tin tuyển dụng</strong>. Chọn lý do, mô tả sự việc và đính kèm bằng chứng nếu có.</li>
          <li><strong>Bài viết hoặc bình luận.</strong> Mở menu của nội dung liên quan trong <a href="/community">Cộng đồng</a> và chọn báo cáo.</li>
          <li><strong>Sự cố trong quá trình tuyển dụng.</strong> Dùng chức năng báo cáo tại hồ sơ ứng tuyển khi có. Bạn có thể gửi email hỗ trợ nếu không thấy chức năng phù hợp.</li>
        </ul>,
      },
      {
        title: "Gửi khiếu nại qua email",
        content: <>
          <p>Với vấn đề về tài khoản, giao dịch gói đăng tin hoặc yêu cầu xem xét lại kết quả, gửi email đến <a href={contactHref("CampusJob - Khiếu nại hoặc báo cáo")}>{supportEmail}</a>. Nêu rõ các thông tin giúp đối chiếu.</p>
          <ul className="list-disc space-y-2 pl-5">
            <li>Email tài khoản và cách liên hệ lại với bạn.</li>
            <li>Đường dẫn tin hoặc bài viết, mã hồ sơ hay mã đơn hàng nếu có.</li>
            <li>Thời điểm xảy ra, mô tả sự việc, bằng chứng liên quan và kết quả bạn mong muốn.</li>
          </ul>
          <p>Che thông tin riêng tư của người khác và giữ lại bản gốc bằng chứng. Không đính kèm mật khẩu, mã OTP hoặc thông tin ngân hàng đầy đủ.</p>
        </>,
      },
      {
        title: "Theo dõi việc xử lý",
        content: <ol className="list-decimal space-y-2 pl-5">
          <li>Sau khi gửi, lưu mã hoặc đường dẫn liên quan và giữ lại email đã gửi.</li>
          <li>CampusJob xem xét thông tin và có thể liên hệ để yêu cầu bằng chứng hoặc chi tiết bổ sung.</li>
          <li>Kiểm tra thông báo trong tài khoản hoặc hộp thư. Khi muốn bổ sung dữ liệu hay đề nghị xem xét lại, tiếp tục trao đổi trong kênh đã gửi yêu cầu.</li>
        </ol>,
      },
    ],
  },
  safety: {
    title: "Quy định an toàn lao động",
    description: "Những điều cần kiểm tra khi tìm việc và nhận ca.",
    sections: [
      { title: "Trước khi nhận việc", content: <p>Không chuyển tiền đặt cọc hay phí giữ chỗ cho bất kỳ nhà tuyển dụng nào. Ưu tiên phỏng vấn ở nơi công cộng hoặc địa điểm làm việc đã được xác minh.</p> },
      { title: "Khi gặp dấu hiệu lừa đảo", content: <p>Trao đổi thông tin công việc qua nền tảng để có bằng chứng khi cần khiếu nại. Gặp dấu hiệu lừa đảo, hãy dùng nút Báo cáo trên tin tuyển dụng.</p> },
    ],
  },
  cv: {
    title: "Hướng dẫn viết hồ sơ",
    description: "Chuẩn bị hồ sơ ứng tuyển trên CampusJob.",
    sections: [
      { title: "Giới thiệu và kỹ năng", content: <p>Giới thiệu ngắn gọn 2–3 câu về bản thân và mục tiêu làm thêm. Liệt kê kỹ năng liên quan đến công việc như giao tiếp, ngoại ngữ và Excel.</p> },
      { title: "Lịch rảnh và CV", content: <p>Ghi rõ lịch rảnh trong tuần để nhà tuyển dụng sắp ca dễ hơn. Đặt CV mặc định để ứng tuyển nhanh chỉ với một thao tác.</p> },
    ],
  },
} satisfies Record<string, InfoPage>

const navigation = ["help", "terms", "privacy", "complaint"] as const
const contentClass = "space-y-3 text-sm leading-7 text-ink-soft sm:text-base [&_a]:font-semibold [&_a]:text-brand [&_a]:underline [&_a]:underline-offset-4 [&_strong]:text-ink"

export default function Info({ slug }: { slug?: string }) {
  const activeSlug = slug && Object.prototype.hasOwnProperty.call(documents, slug)
    ? slug as keyof typeof documents
    : "help"
  const info = documents[activeSlug]

  useEffect(() => {
    const previousTitle = document.title
    document.title = info.title + " | CampusJob"
    return () => { document.title = previousTitle }
  }, [info.title])

  return (
    <main className="flex-1 bg-snow" aria-labelledby="info-title">
      <div className="border-b border-rule bg-linear-to-br from-white via-snow to-sky">
        <div className="mx-auto max-w-6xl px-5 py-9 sm:py-12">
          <a href="/home" className="inline-flex items-center gap-2 rounded-sm text-sm font-semibold text-brand hover:underline">
            <span aria-hidden="true">←</span> Trang chủ
          </a>
          <h1 id="info-title" className="mt-4 font-display text-3xl font-extrabold tracking-tight text-navy sm:text-5xl">
            {info.title}
          </h1>
          <p className="mt-3 max-w-2xl text-sm leading-7 text-ink-soft sm:text-base">{info.description}</p>
        </div>
      </div>

      <div className="mx-auto grid max-w-6xl items-start gap-6 px-5 py-7 sm:py-10 lg:grid-cols-[16rem_minmax(0,1fr)] lg:gap-10">
        <nav aria-label="Hỗ trợ và pháp lý" className="rounded-2xl border border-rule bg-white p-2 lg:sticky lg:top-24">
          <ul className="grid grid-cols-2 gap-1 lg:grid-cols-1">
            {navigation.map((item) => (
              <li key={item}>
                <a
                  href={"/info/" + item}
                  aria-current={item === activeSlug ? "page" : undefined}
                  className="flex h-full items-center rounded-xl px-3 py-3 text-sm font-semibold leading-snug text-ink-soft hover:bg-snow hover:text-brand aria-[current=page]:bg-sky aria-[current=page]:text-brand-deep"
                >
                  {documents[item].title}
                </a>
              </li>
            ))}
          </ul>
        </nav>

        {activeSlug === "help" ? (
          <div className="min-w-0 space-y-3">
            {info.sections.map(({ title, content }, index) => (
              <details key={title} open={index === 0} className="group rounded-2xl border border-rule bg-white">
                <summary className="flex cursor-pointer list-none items-center justify-between gap-4 rounded-2xl px-5 py-4 font-semibold text-ink hover:text-brand [&::-webkit-details-marker]:hidden">
                  {title}
                  <span aria-hidden="true" className="shrink-0 text-lg leading-none text-brand group-open:hidden">+</span>
                  <span aria-hidden="true" className="hidden shrink-0 text-lg leading-none text-brand group-open:inline">−</span>
                </summary>
                <div className={"px-5 pb-5 " + contentClass}>{content}</div>
              </details>
            ))}
            <div className="flex flex-wrap items-center justify-between gap-4 rounded-2xl border border-rule bg-mist px-5 py-5">
              <div>
                <h2 className="font-semibold">Bạn cần hỗ trợ thêm?</h2>
                <p className="mt-1 text-sm text-ink-soft">{supportEmail}</p>
              </div>
              <a href={contactHref("CampusJob - Yêu cầu hỗ trợ")} className={linkBtn()}>Gửi email hỗ trợ</a>
            </div>
          </div>
        ) : (
          <article className="min-w-0 divide-y divide-rule rounded-2xl border border-rule bg-white px-5 sm:px-8">
            {info.sections.map(({ title, content }) => (
              <section key={title} className="space-y-2 py-5 sm:py-6">
                <h2 className="font-display text-lg font-bold text-navy">{title}</h2>
                <div className={contentClass}>{content}</div>
              </section>
            ))}
          </article>
        )}
      </div>
    </main>
  )
}
